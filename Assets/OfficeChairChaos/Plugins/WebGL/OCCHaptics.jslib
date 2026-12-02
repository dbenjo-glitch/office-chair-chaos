mergeInto(LibraryManager.library, {
  OCC_Vibrate: function (ms) {
    try { if (navigator.vibrate) navigator.vibrate(ms); } catch (e) {}
  }
});
