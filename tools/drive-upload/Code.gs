// LINE TACTICS 기록 받기 (Google Apps Script 웹 앱)
// 내 드라이브의 "LineTactics 기록/<모드>" 폴더에 판마다 zip 파일 하나를 쌓고, 게임의 기록실에는 판의 요약을 돌려준다.
// 모드를 리셋하려면 아래 VERSIONS의 그 모드 번호를 올리고 다시 배포한다(게임의 번호도 같이 올린다).
// 보내는 쪽은 번호를 바꾸지 못하므로, 주소를 아는 사람이 폴더를 지울 수는 없다.
// 코드를 바꾸면: 배포 > 배포 관리 > 연필 > 버전 "새 버전" > 배포 (주소는 그대로다).
const ROOT = 'LineTactics 기록';
const MODES = ['solo', 'team', 'watch', 'online', 'challenge', 'practice', 'daily', 'expedition', 'protect', 'lab'];
const VERSIONS = { solo: 1, team: 1, watch: 1, online: 1, challenge: 1, practice: 1, daily: 1, expedition: 1, protect: 1, lab: 1 };
const DAILY = 1000;      // 하루에 받는 파일 수의 한도
const LIMIT = 1400000;   // 파일 하나의 한도(글자로 바꾼 길이, zip 약 1MB). 게임이 이보다 작게 줄여 보낸다.
const PAGE = 100;  // 요약을 한 번에 돌려주는 판의 수
// 오래된 기록 정리: 최신 게임보다 KEEP 버전 이상 뒤처진 판은 휴지통으로 보낸다(30일 안에는 되살릴 수 있다).
// 최신 번호는 저장소의 코드에서 읽는다. 보낸 파일의 말은 믿지 않으므로, 주소를 아는 사람이 기록을 지울 수는 없다.
const KEEP = 5;
const SOURCE = 'https://raw.githubusercontent.com/Shinhuichan/Line_Tactics/test/core-and-graphics/Assets/2.%20Scripts/Game/RecordUpload.cs';
const OLD_NAMES = { '12-27': 1, '12-28': 2, '12-28b': 3, '12-28c': 4 }; // 번호를 적기 전의 판

// 처음 한 번 실행해 권한을 허용한다.
function setup() {
  folder(DriveApp.getRootFolder(), ROOT);
  Logger.log('최신 게임 번호: ' + latestBuild());
}

function doGet(e) {
  const params = (e && e.parameter) || {};
  if (params.list === undefined) return answer('ok LineTactics 기록 받기가 켜져 있습니다');
  tidy();
  try {
    return answer(JSON.stringify(list(params.list, params.token)));
  } catch (error) {
    return answer(JSON.stringify({ ok: false, error: String(error) }));
  }
}

function list(mode, token) {
  if (MODES.indexOf(mode) < 0) return { ok: false };
  if (!token) reset(mode);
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
      build: meta.game_no || 0,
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
    if (MODES.indexOf(body.mode) < 0 || !/^[\w.-]{1,80}\.zip$/.test(body.name) || !body.data || body.data.length > LIMIT)
      return answer('reject');
    if (ver < VERSIONS[body.mode]) return answer('ok old'); // 옛 규칙의 판은 버린다
    if (ver !== VERSIONS[body.mode]) return answer('hold'); // 스크립트를 아직 다시 배포하지 않았다
    reset(body.mode);
    tidy();
    lock.waitLock(30000);
    const props = PropertiesService.getScriptProperties();
    const today = Utilities.formatDate(new Date(), 'Asia/Seoul', 'yyyyMMdd');
    const count = props.getProperty('day') === today ? Number(props.getProperty('count')) : 0;
    if (count >= DAILY) return answer('later');
    const root = folder(DriveApp.getRootFolder(), ROOT);
    const mode = folder(root, body.mode);
    if (!mode.getFilesByName(body.name).hasNext()) {
      const blob = Utilities.newBlob(Utilities.base64Decode(body.data), 'application/zip', body.name);
      const summary = summarize(blob, body.name);
      if (summary === '-') return answer('reject'); // 게임의 기록이 아닌 것은 받지 않는다
      if (tooOld(JSON.parse(summary), Number(props.getProperty('latest') || 0))) return answer('ok old');
      mode.createFile(blob).setDescription(summary);
    }
    props.setProperties({ day: today, count: String(count + 1) });
    return answer('ok');
  } catch (error) {
    return answer('error ' + error);
  } finally {
    lock.releaseLock();
  }
}

// VERSIONS의 번호가 올라간 모드는 옛 폴더를 휴지통으로 보낸다(30일 안에는 되살릴 수 있다).
function reset(mode) {
  const lock = LockService.getScriptLock();
  lock.waitLock(30000);
  try {
    const props = PropertiesService.getScriptProperties();
    const stored = Number(props.getProperty('ver_' + mode) || 0);
    if (stored === VERSIONS[mode]) return;
    if (stored && stored < VERSIONS[mode]) {
      const old = folder(DriveApp.getRootFolder(), ROOT).getFoldersByName(mode);
      while (old.hasNext()) old.next().setTrashed(true);
    }
    props.setProperty('ver_' + mode, String(VERSIONS[mode]));
  } finally {
    lock.releaseLock();
  }
}

// 저장소의 최신 게임 번호. 한 시간에 한 번만 다시 읽고, 못 읽으면 전에 읽은 값(없으면 0: 아무것도 지우지 않는다).
function latestBuild() {
  const props = PropertiesService.getScriptProperties();
  const now = Date.now();
  if (now - Number(props.getProperty('checked') || 0) > 3600000) {
    try {
      const found = UrlFetchApp.fetch(SOURCE).getContentText().match(/GAME_BUILD = (\d+)/);
      if (found) props.setProperty('latest', found[1]);
    } catch (error) {
      Logger.log(error);
    }
    props.setProperty('checked', String(now));
  }
  return Number(props.getProperty('latest') || 0);
}

function tooOld(summary, latest) {
  return latest > 0 && latest - (summary.build || OLD_NAMES[summary.version] || 0) >= KEEP;
}

// 최신 번호가 바뀌었을 때 한 번 훑는다. 많으면 200개씩 나눠 치운다. 실패해도 기록 받기는 계속된다.
function tidy() {
  const lock = LockService.getScriptLock();
  try {
    const latest = latestBuild();
    const props = PropertiesService.getScriptProperties();
    if (latest <= KEEP - 1 || Number(props.getProperty('swept') || 0) === latest) return;
    lock.waitLock(30000);
    const roots = DriveApp.getRootFolder().getFoldersByName(ROOT);
    if (!roots.hasNext()) return;
    const root = roots.next();
    let trashed = 0;
    for (let i = 0; i < MODES.length; i++) {
      const found = root.getFoldersByName(MODES[i]);
      if (!found.hasNext()) continue;
      const files = found.next().getFiles();
      while (files.hasNext()) {
        const file = files.next();
        let summary = file.getDescription();
        if (!summary) {
          summary = summarize(file.getBlob(), file.getName());
          file.setDescription(summary);
        }
        if (summary === '-' || !tooOld(JSON.parse(summary), latest)) continue;
        file.setTrashed(true);
        if (++trashed >= 200) return; // 나머지는 다음 요청에서
      }
    }
    props.setProperty('swept', String(latest));
  } catch (error) {
    Logger.log(error);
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
