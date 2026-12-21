// 示範用：向 WebView 要求地理位置，回報權限被拒絕、允許或無法判定。
// 宿主頁的內容安全政策只允許自身的腳本，因此以獨立的腳本檔提供，不使用 eval。
window.desktopKitSample = window.desktopKitSample || {};

window.desktopKitSample.probeGeolocation = function () {
  return new Promise(function (resolve) {
    if (!navigator.geolocation) {
      resolve('other');
      return;
    }

    navigator.geolocation.getCurrentPosition(
      function () {
        resolve('granted');
      },
      function (error) {
        // 錯誤碼 1 為 PERMISSION_DENIED。
        resolve(error && error.code === 1 ? 'denied' : 'other');
      },
      { timeout: 5000 }
    );
  });
};
