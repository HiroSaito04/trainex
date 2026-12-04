mergeInto(LibraryManager.library, {
  TrainexEmitCommand: function (ptr) {
    try {
      var value = JSON.parse(UTF8ToString(ptr));
      window.dispatchEvent(new CustomEvent('trainex-unity-command', {detail:value}));
    } catch (err) { console.error('[TRAINEX] Unity command:', err); }
  },
  TrainexSignalReady: function () {
    window.dispatchEvent(new Event('trainex-unity-ready'));
  }
});
