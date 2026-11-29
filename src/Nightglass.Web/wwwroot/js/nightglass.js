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

  async share(url, title) {
    if (navigator.share) {
      try { await navigator.share({ url, title }); return true; } catch { return false; }
    }
    try { await navigator.clipboard.writeText(url); return true; } catch { return false; }
  },
};
