// Tarayıcı fare kilidini her zaman vermez: Esc ile bırakıldıktan hemen sonra ya da sayfa bir çerçevenin
// içindeyken isteği reddeder. Reddedilen istek yakalanmazsa Unity sayfada hata penceresi açar.
// Burada istek sarılır ve reddi sessizce yutulur; oyun "Bakmak için tıkla" yazısıyla yeniden ister.
mergeInto(LibraryManager.library, {
  FareKilidiHatasiniYakala: function () {
    if (typeof window === 'undefined' || window.__fareKilidiYakalandi) return;
    window.__fareKilidiYakalandi = true;

    var asil = Element.prototype.requestPointerLock;
    if (asil) {
      Element.prototype.requestPointerLock = function () {
        try {
          var sonuc = asil.apply(this, arguments);
          if (sonuc && typeof sonuc.catch === 'function') sonuc.catch(function () {});
          return sonuc;
        } catch (hata) {
          return undefined;
        }
      };
    }

    window.addEventListener('unhandledrejection', function (olay) {
      var neden = olay && olay.reason;
      var ad = neden && neden.name ? String(neden.name) : '';
      var mesaj = neden && neden.message ? String(neden.message) : String(neden || '');
      if (ad === 'WrongDocumentError' || /pointer ?lock|exited the lock/i.test(mesaj)) olay.preventDefault();
    });
  },

  // Tarayıcı kilidi gerçekten verdi mi? (Unity kilit istendikten sonra reddedilse de "kilitli" der.)
  FareKilitliMi: function () {
    return (typeof document !== 'undefined' && document.pointerLockElement) ? 1 : 0;
  }
});
