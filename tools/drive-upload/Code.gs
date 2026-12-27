// LINE TACTICS 기록 받기 (Google Apps Script 웹 앱)
// 내 드라이브의 "LineTactics 기록/<모드>" 폴더에 판마다 zip 파일 하나를 쌓는다.
// 게임이 어떤 모드의 번호를 올려 보내면 그 모드 폴더만 휴지통으로 보내고 새로 쌓는다.
const ROOT = 'LineTactics 기록';
const MODES = ['solo', 'team', 'watch', 'online', 'challenge', 'practice', 'daily', 'expedition', 'protect', 'lab'];
const DAILY = 500; // 하루에 받는 파일 수의 한도

// 처음 한 번 실행해 권한을 허용한다.
function setup() {
  folder(DriveApp.getRootFolder(), ROOT);
}

function doGet() {
  return answer('ok LineTactics 기록 받기가 켜져 있습니다');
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
    if (!mode.getFilesByName(body.name).hasNext())
      mode.createFile(Utilities.newBlob(Utilities.base64Decode(body.data), 'application/zip', body.name));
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
