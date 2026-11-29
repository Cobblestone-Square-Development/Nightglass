// Small browser helpers the Blazor app can't do on its own.
window.nightglass = {
  // Tell .NET when the page becomes visible again (phone unlocked, tab switched back) so it can reconnect.
  onVisible(dotnetRef) {
    document.addEventListener("visibilitychange", () => {
      if (document.visibilityState === "visible") dotnetRef.invokeMethodAsync("OnVisible");
    });
  },

  // Keep receiving pointer moves while a finger/mouse drags the reveal slider.
  capturePointer(element, pointerId) {
    try { element.setPointerCapture(pointerId); } catch { /* element gone */ }
  },

  // Warm the sky at dawn.
  dayMode(on) {
    document.body.classList.toggle("is-day", !!on);
  },

  width(element) {
    return element?.clientWidth ?? 300;
  },

  // TV / table screen: keep the display awake, hide the cursor and controls when idle, F for fullscreen.
  // Returns whether fullscreen is available here (it isn't on iPhone, or when already running as a home-screen app).
  screenMode(on) {
    const s = (this._screen ??= { lock: null, idleTimer: 0 });
    const wake = async () => {
      if (!s.on || document.visibilityState !== "visible" || !("wakeLock" in navigator)) return;
      try { s.lock = await navigator.wakeLock.request("screen"); } catch { /* denied or unsupported */ }
    };
    const poke = () => {
      document.body.classList.remove("idle");
      clearTimeout(s.idleTimer);
      s.idleTimer = setTimeout(() => document.body.classList.add("idle"), 3000);
    };
    const key = e => { if (e.key === "f" || e.key === "F") this.toggleFullscreen(); };
    s.on = on;
    if (on && !s.listening) {
      s.listening = true;
      s.wake = wake; s.poke = poke; s.key = key;
      document.addEventListener("visibilitychange", wake);
      document.addEventListener("pointermove", poke);
      document.addEventListener("pointerdown", poke);
      document.addEventListener("keydown", key);
      wake();
      poke();
    } else if (!on && s.listening) {
      s.listening = false;
      document.removeEventListener("visibilitychange", s.wake);
      document.removeEventListener("pointermove", s.poke);
      document.removeEventListener("pointerdown", s.poke);
      document.removeEventListener("keydown", s.key);
      clearTimeout(s.idleTimer);
      document.body.classList.remove("idle");
      s.lock?.release?.();
      s.lock = null;
    }
    const standalone = matchMedia("(display-mode: fullscreen), (display-mode: standalone)").matches || navigator.standalone;
    return !standalone && !!(document.documentElement.requestFullscreen || document.documentElement.webkitRequestFullscreen);
  },

  toggleFullscreen() {
    const el = document.documentElement;
    if (document.fullscreenElement || document.webkitFullscreenElement) {
      (document.exitFullscreen || document.webkitExitFullscreen)?.call(document);
    } else {
      (el.requestFullscreen || el.webkitRequestFullscreen)?.call(el);
    }
  },

  async share(url, title) {
    if (navigator.share) {
      try { await navigator.share({ url, title }); return true; } catch { return false; }
    }
    try { await navigator.clipboard.writeText(url); return true; } catch { return false; }
  },
};
