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

  // The room page: the 3D table fills the screen behind the instructions (top) and the tray (bottom). Tell the scene
  // which seat is "you" and how much of the screen they cover, so it frames the table in the space between.
  table(scene, hud, tray, you, me) {
    const t = (this._table ??= { scene: null, ro: null, you: undefined, me: "", last: "" });
    const on = !!(scene && hud && tray);
    document.body.classList.toggle("on-table", on);
    if (!on) { t.ro?.disconnect(); t.ro = null; t.scene = null; t.last = ""; t.you = undefined; t.me = ""; document.body.classList.remove("table-ready"); return; }
    // The scene says when its first frame is drawn: drop the loading screen.
    if (!t.onReady) {
      t.onReady = (e) => { if (e.data?.type === "nightglass:ready" && e.source === t.scene?.contentWindow) document.body.classList.add("table-ready"); };
      window.addEventListener("message", t.onReady);
    }
    const send = (msg) => { try { scene.contentWindow?.postMessage(msg, location.origin); } catch { /* not loaded */ } };
    const insets = (force) => {
      const wide = this._wide?.mq.matches;
      // While the tray is slid up over the table, keep framing the table as for the closed tray.
      if (!wide && tray.classList.contains("open") && t.last) return;
      const top = Math.round(hud.getBoundingClientRect().bottom);
      // On a computer the tray is a panel at the side; on a phone it's at the bottom.
      const right = wide ? Math.round(window.innerWidth - tray.getBoundingClientRect().left) : 0;
      const bottom = wide ? 0 : Math.round(window.innerHeight - tray.getBoundingClientRect().top);
      const key = `${top}:${bottom}:${right}`;
      if (!force && key === t.last) return;
      t.last = key;
      send({ type: "nightglass:insets", top, bottom, left: 0, right });
    };
    if (t.scene !== scene) {
      t.ro?.disconnect();
      t.scene = scene;
      t.ro = new ResizeObserver(() => insets(false));
      t.ro.observe(hud); t.ro.observe(tray); t.ro.observe(document.body);
      scene.addEventListener("load", () => {
        insets(true);
        send({ type: "nightglass:you", seat: t.you ?? null });
        if (t.me) send({ type: "nightglass:me", ...JSON.parse(t.me) });
      });
    }
    insets(false);
    if (you !== t.you) { t.you = you; send({ type: "nightglass:you", seat: you ?? null }); }
    // Your role and whether it's your turn: only ever sent to this phone's own table.
    const meKey = JSON.stringify(me ?? null);
    if (meKey !== t.me) { t.me = meKey; if (me) send({ type: "nightglass:me", ...me }); }
  },

  // Tell the room page whether this is a wide screen (a computer), where the tray sits at the side. null stops.
  watchWide(dotnetRef) {
    const w = (this._wide ??= { mq: window.matchMedia("(min-width: 900px)"), ref: null, on: null });
    if (w.on) { w.mq.removeEventListener("change", w.on); w.on = null; }
    w.ref = dotnetRef;
    if (!dotnetRef) return;
    w.on = () => dotnetRef.invokeMethodAsync("SetWide", w.mq.matches).catch(() => {});
    w.mq.addEventListener("change", w.on);
    w.on();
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

  // Draw the results onto a canvas (nothing is uploaded) and hand the PNG to the share sheet, or download it.
  async drawResults(card) {
    await document.fonts?.ready;
    const css = getComputedStyle(document.documentElement);
    const serif = css.getPropertyValue("--serif").trim() || "Georgia, serif";
    const sans = css.getPropertyValue("--sans").trim() || "system-ui, sans-serif";
    const colour = { village: "#e8a94f", wolves: "#d9475a", solo: "#a678e8" };
    const W = 1080, pad = 72, rowH = 96;
    const H = 360 + card.rows.length * rowH + 200;
    const canvas = document.createElement("canvas");
    canvas.width = W; canvas.height = H;
    const g = canvas.getContext("2d");

    const bg = g.createLinearGradient(0, 0, 0, H);
    bg.addColorStop(0, "#151a2e"); bg.addColorStop(1, "#0b0d17");
    g.fillStyle = bg; g.fillRect(0, 0, W, H);
    g.fillStyle = "#f3ecd6";
    g.shadowColor = "rgba(243,236,214,0.5)"; g.shadowBlur = 40;
    g.beginPath(); g.arc(W - pad - 40, pad + 40, 40, 0, Math.PI * 2); g.fill();
    g.shadowBlur = 0;

    const text = (str, x, y, font, fill, align = "left") => {
      g.font = font; g.fillStyle = fill; g.textAlign = align; g.fillText(str, x, y);
      return g.measureText(str).width;
    };
    text(card.title.toUpperCase(), pad, pad + 20, `500 26px ${sans}`, "#8c8fa6");
    text(card.verdict, pad, pad + 110, `600 72px ${serif}`, "#f3ecd6");
    text(card.deaths, pad, pad + 165, `400 34px ${sans}`, "#c9c6d6");

    const top = 300;
    text("PLAYER", pad, top, `600 20px ${sans}`, "#6d7088");
    text("CARD", 380, top, `600 20px ${sans}`, "#6d7088");
    text("VOTED", W - pad, top, `600 20px ${sans}`, "#6d7088", "right");
    card.rows.forEach((r, i) => {
      const y = top + 30 + i * rowH;
      g.fillStyle = r.won ? "rgba(243,236,214,0.07)" : "rgba(255,255,255,0.025)";
      g.beginPath(); g.roundRect(pad - 20, y, W - 2 * pad + 40, rowH - 14, 18); g.fill();
      const mid = y + (rowH - 14) / 2 + 12;
      const nameW = text((r.died ? "☠ " : "") + r.name, pad, mid, `600 34px ${sans}`, r.died ? "#9a9cb0" : "#f3ecd6");
      if (r.won) text("★", pad + nameW + 14, mid, `600 28px ${sans}`, "#f3ecd6");
      let x = 380;
      if (r.starting.name !== r.final.name) {
        x += text(r.starting.name, x, mid, `400 30px ${serif}`, "#8c8fa6") + 14;
        x += text("→", x, mid, `400 28px ${sans}`, "#6d7088") + 14;
      }
      text(r.final.name, x, mid, `600 34px ${serif}`, colour[r.final.team] ?? "#f3ecd6");
      text(r.vote, W - pad, mid, `400 28px ${sans}`, "#c9c6d6", "right");
    });

    const cy = top + 30 + card.rows.length * rowH + 50;
    text("CENTER", pad, cy, `600 20px ${sans}`, "#6d7088");
    let x = pad;
    card.center.forEach((c, i) => {
      if (i) x += text("·", x, cy + 50, `400 34px ${serif}`, "#6d7088") + 18;
      x += text(c.name, x, cy + 50, `600 34px ${serif}`, colour[c.team] ?? "#f3ecd6") + 18;
    });
    text(card.date, pad, H - 50, `400 24px ${sans}`, "#6d7088");
    text("Nightglass", W - pad, H - 50, `600 30px ${serif}`, "#8c8fa6", "right");
    return canvas;
  },

  async shareResults(card) {
    try {
      const canvas = await this.drawResults(card);
      const blob = await new Promise(r => canvas.toBlob(r, "image/png"));
      const file = new File([blob], "nightglass-results.png", { type: "image/png" });
      if (navigator.canShare?.({ files: [file] })) {
        try { await navigator.share({ files: [file], title: card.title }); return "shared"; }
        catch (e) { if (e?.name === "AbortError") return "cancelled"; }
      }
      const a = document.createElement("a");
      a.href = URL.createObjectURL(blob); a.download = file.name;
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(a.href), 5000);
      return "downloaded";
    } catch {
      return "failed";
    }
  },

  async share(url, title) {
    if (navigator.share) {
      try { await navigator.share({ url, title }); return true; } catch { return false; }
    }
    try { await navigator.clipboard.writeText(url); return true; } catch { return false; }
  },
};
