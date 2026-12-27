// LINE TACTICS 기록 받기 (Google Apps Script 웹 앱)
// 내 드라이브의 "LineTactics 기록/<모드>" 폴더에 판마다 zip 파일 하나를 쌓고, 게임의 기록실에는 판의 요약을 돌려준다.
// 게임이 어떤 모드의 번호를 올려 보내면 그 모드 폴더만 휴지통으로 보내고 새로 쌓는다.
// 코드를 바꾸면: 배포 > 배포 관리 > 연필 > 버전 "새 버전" > 배포 (주소는 그대로다).
const ROOT = 'LineTactics 기록';
const MODES = ['solo', 'team', 'watch', 'online', 'challenge', 'practice', 'daily', 'expedition', 'protect', 'lab'];
const DAILY = 500; // 하루에 받는 파일 수의 한도
const PAGE = 100;  // 요약을 한 번에 돌려주는 판의 수

// 처음 한 번 실행해 권한을 허용한다.
function setup() {
  folder(DriveApp.getRootFolder(), ROOT);
}

function doGet(e) {
  const params = (e && e.parameter) || {};
  if (params.list === undefined) return answer('ok LineTactics 기록 받기가 켜져 있습니다');
  try {
    return answer(JSON.stringify(list(params.list, params.token)));
  } catch (error) {
    return answer(JSON.stringify({ ok: false, error: String(error) }));
  }
}

function list(mode, token) {
  if (MODES.indexOf(mode) < 0) return { ok: false };
  const items = [];
  let files;
  if (token) files = DriveApp.continueFileIterator(token);
  else {
    const roots = DriveApp.getRootFolder().getFoldersByName(ROOT);
    if (!roots.hasNext()) return { ok: true, items: items, next: '' };
    const found = roots.next().getFoldersByName(mode);
    if (!found.hasNext()) return { ok: true, items: items, next: '' };
    files = found.next().getFiles();
  }
  while (files.hasNext() && items.length < PAGE) {
    const file = files.next();
    let summary = file.getDescription();
    if (!summary) { // 옛 코드로 받은 파일은 처음 볼 때 요약한다
      summary = summarize(file.getBlob(), file.getName());
      file.setDescription(summary);
    }
    if (summary !== '-') items.push(JSON.parse(summary));
  }
  return { ok: true, items: items, next: files.hasNext() ? files.getContinuationToken() : '' };
}

// zip 안의 첫 줄(설정)과 끝 줄(결과)만 뽑는다. 못 읽으면 '-'.
function summarize(blob, name) {
  try {
    const parts = Utilities.unzip(blob.setContentType('application/zip'));
    const log = parts.filter(function (p) { return p.getName() === 'match.jsonl'; })[0];
    const lines = log.getDataAsString('UTF-8').trim().split('\n');
    const meta = JSON.parse(lines[0]);
    const last = JSON.parse(lines[lines.length - 1]);
    const ended = last.k === 'end';
    return JSON.stringify({
      id: meta.id || name.replace(/ \(\d+\)/, ''),
      when: meta.when || '',
      mode: name.split('_')[0],
      version: meta.game || '초기',
      difficulty: meta.difficulty ? meta.difficulty[1] : '',
      race: meta.race,
      guest: meta.mode === 'online_guest',
      ended: ended,
      winner: ended ? last.winner : 0,
      seconds: ended ? Math.round(last.t) : 0
    });
  } catch (error) {
    return '-';
  }
}

function doPost(e) {
  const lock = LockService.getScriptLock();
  try {
    const body = JSON.parse(e.postData.contents);
    const ver = Math.floor(body.ver);
    if (MODES.indexOf(body.mode) < 0 || !/^[\w.-]{1,80}\.zip$/.test(body.name) || !(ver >= 1 && ver <= 1000) || body.data.length > 14000000)
      return answer('reject');
    lock.waitLock(30000);
    const props = PropertiesService.getScriptProperties();
    const stored = Number(props.getProperty('ver_' + body.mode) || 0);
    if (ver < stored) return answer('ok old'); // 옛 판의 게임이 보낸 것은 버린다
    if (stored && ver > stored + 10) return answer('reject');
    const today = Utilities.formatDate(new Date(), 'Asia/Seoul', 'yyyyMMdd');
    const count = props.getProperty('day') === today ? Number(props.getProperty('count')) : 0;
    if (count >= DAILY) return answer('later');
    const root = folder(DriveApp.getRootFolder(), ROOT);
    if (stored && ver > stored) {
      const old = root.getFoldersByName(body.mode);
      while (old.hasNext()) old.next().setTrashed(true);
    }
    const mode = folder(root, body.mode);
    if (!mode.getFilesByName(body.name).hasNext()) {
      const blob = Utilities.newBlob(Utilities.base64Decode(body.data), 'application/zip', body.name);
      mode.createFile(blob).setDescription(summarize(blob, body.name));
    }
    props.setProperties({ ['ver_' + body.mode]: String(ver), day: today, count: String(count + 1) });
    return answer('ok');
  } catch (error) {
    return answer('error ' + error);
  } finally {
    lock.releaseLock();
  }
}

function folder(parent, name) {
  const found = parent.getFoldersByName(name);
  return found.hasNext() ? found.next() : parent.createFolder(name);
}

function answer(text) {
  return ContentService.createTextOutput(text);
}
