(function () {
  "use strict";

  // TaskbarLyrics native colors are stored as unsigned 0xAARRGGBB integers.
  // Light taskbar: dark neutral text. Dark taskbar: the original white text.
  var LIGHT_PALETTE = { primary: 4279900698, secondary: 4282203453 }; // #1A1A1A / #3D3D3D
  var DARK_PALETTE = { primary: 4294967295, secondary: 4294967295 };  // #FFFFFF / #FFFFFF
  var POLL_MS = 2000;

  var state = {
    dark: null,
    primary: null,
    secondary: null,
    appliedAt: 0,
    attempts: 0,
    error: null,
  };
  window.__taskbarLyricsAutoColorState = state;

  function systemPrefersDark() {
    try {
      return !!(window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches);
    } catch (error) {
      return false;
    }
  }

  function taskbarApiReady() {
    try {
      var native = window.betterncm_native && window.betterncm_native.native_plugin;
      if (!native || typeof native.call !== "function" || typeof native.getRegisteredAPIs !== "function") return false;
      var apis = native.getRegisteredAPIs();
      return !!apis && apis.indexOf("taskbar_lyrics.config") !== -1;
    } catch (error) {
      return false;
    }
  }

  function callNative(name, args) {
    try {
      window.betterncm_native.native_plugin.call(name, args);
      return true;
    } catch (error) {
      state.error = String(error && error.message || error);
      return false;
    }
  }

  function applyColors() {
    state.attempts++;
    if (!taskbarApiReady()) return false;
    var dark = systemPrefersDark();
    var palette = dark ? DARK_PALETTE : LIGHT_PALETTE;
    var ok = callNative("taskbar_lyrics.config", ["color_primary", String(palette.primary)]);
    if (ok) ok = callNative("taskbar_lyrics.config", ["color_secondary", String(palette.secondary)]);
    if (!ok) return false;
    // Re-invalidate because TaskbarLyrics restores its persisted colors on startup.
    // This is cheap and ensures the palette is visible even while playback is paused.
    callNative("taskbar_lyrics.redraw", []);
    var changed = state.dark !== dark || state.primary !== palette.primary || state.secondary !== palette.secondary;
    state.dark = dark;
    state.primary = palette.primary;
    state.secondary = palette.secondary;
    state.appliedAt = Date.now();
    state.error = null;
    if (changed) {
      console.info("[TaskbarLyricsAutoColor] applied " + (dark ? "dark" : "light") + " taskbar palette");
    }
    return true;
  }

  function applySoon() {
    [0, 250, 750, 1500, 3000, 6000].forEach(function (delay) {
      window.setTimeout(applyColors, delay);
    });
  }

  try {
    var media = window.matchMedia("(prefers-color-scheme: dark)");
    if (typeof media.addEventListener === "function") {
      media.addEventListener("change", function () { applyColors(); applySoon(); });
    } else if (typeof media.addListener === "function") {
      media.addListener(function () { applyColors(); applySoon(); });
    }
  } catch (error) {
    state.error = String(error && error.message || error);
  }

  window.setInterval(applyColors, POLL_MS);
  applySoon();
  console.info("[TaskbarLyricsAutoColor] loaded");
})();
