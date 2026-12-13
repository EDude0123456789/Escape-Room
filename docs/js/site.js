// The Locked Lodge - small site scripts (no libraries)

// 1. Mobile menu toggle
const toggle = document.querySelector(".nav-toggle");
const navList = document.querySelector(".nav-list");
if (toggle && navList) {
  toggle.addEventListener("click", () => {
    const open = navList.classList.toggle("open");
    toggle.setAttribute("aria-expanded", String(open));
  });
}

// 2. Screenshot lightbox (uses the built-in <dialog> element)
const lightbox = document.querySelector(".lightbox");
if (lightbox) {
  const bigImg = lightbox.querySelector("img");
  const caption = lightbox.querySelector("p");

  document.querySelectorAll(".gallery button").forEach((btn) => {
    btn.addEventListener("click", () => {
      const img = btn.querySelector("img");
      bigImg.src = img.src;
      bigImg.alt = img.alt;
      caption.textContent = btn.closest("figure").querySelector("figcaption").textContent;
      lightbox.showModal();
    });
  });

  lightbox.querySelector(".close").addEventListener("click", () => lightbox.close());
  // Click outside the picture closes it too
  lightbox.addEventListener("click", (e) => {
    if (e.target === lightbox) lightbox.close();
  });
}

// 3. Game page: loads the Unity game straight into the Play page.
//
// The game used to sit in an <iframe> showing Unity's own page (game/index.html).
// Safari refuses to lock the mouse inside an iframe (WrongDocumentError), so
// the cursor could still wander to the Dock. Now the Play page reads the file
// names from Unity's page and starts the game on its own <canvas>, so the game
// is part of the top page and the mouse lock works. Nothing here needs to
// change when the game is rebuilt.
const player = document.querySelector("#player");
const canvas = document.querySelector("#game-canvas");
const fullscreenBtn = document.querySelector("#fullscreen-btn");
if (player && canvas) {
  const loading = document.querySelector("#game-loading");
  const log = (msg) => console.info("[site] " + msg);
  let game = null; // the running Unity game, once it has started

  let siteLeavingFullscreen = false; // true while our own button exits full screen

  // Our button toggles full screen on and off.
  if (fullscreenBtn) {
    fullscreenBtn.addEventListener("click", () => {
      if (document.fullscreenElement || document.webkitFullscreenElement) {
        siteLeavingFullscreen = true;
        if (document.exitFullscreen) document.exitFullscreen();
        else if (document.webkitExitFullscreen) document.webkitExitFullscreen();
        return;
      }
      if (player.requestFullscreen) player.requestFullscreen();
      else if (player.webkitRequestFullscreen) player.webkitRequestFullscreen();
      canvas.focus();
    });
  }
  canvas.addEventListener("mousedown", () => canvas.focus());

  // In the outdoor area the mouse is never locked, so Esc only leaves full
  // screen, and the browser keeps that key press from the game. When full
  // screen ends by itself (not from our button), tell the game to pause so
  // one Esc press is enough there too.
  const onFullscreenChange = () => {
    if (document.fullscreenElement || document.webkitFullscreenElement) return;
    if (!siteLeavingFullscreen && game) {
      try { game.SendMessage("GameHUD", "BrowserLeftFullscreen"); } catch (e) { /* no HUD in this scene */ }
    }
    siteLeavingFullscreen = false;
  };
  document.addEventListener("fullscreenchange", onFullscreenChange);
  document.addEventListener("webkitfullscreenchange", onFullscreenChange);

  makePointerLockSafe();
  startGame();

  // Reads Unity's generated page to find the build's file names and settings.
  async function readBuildConfig() {
    const res = await fetch("game/index.html", { cache: "no-cache" });
    if (!res.ok) return null;
    const html = await res.text();
    const buildUrl = (html.match(/var\s+buildUrl\s*=\s*"([^"]*)"/) || [])[1];
    const loader = (html.match(/loaderUrl\s*=\s*buildUrl\s*\+\s*"([^"]+)"/) || [])[1];
    if (buildUrl === undefined || !loader) return null; // still the placeholder page

    const config = {};
    for (const m of html.matchAll(/(\w+Url)\s*:\s*buildUrl\s*\+\s*"([^"]+)"/g)) {
      config[m[1]] = "game/" + buildUrl + m[2];
    }
    for (const m of html.matchAll(/(companyName|productName|productVersion)\s*:\s*"([^"]*)"/g)) {
      config[m[1]] = m[2];
    }
    config.streamingAssetsUrl = "game/StreamingAssets";
    return { loaderUrl: "game/" + buildUrl + loader, config };
  }

  async function startGame() {
    let build = null;
    try { build = await readBuildConfig(); } catch (e) { /* fall through */ }

    if (!build) {
      // No WebGL build yet: show the placeholder page instead.
      const frame = document.createElement("iframe");
      frame.src = "game/index.html";
      frame.title = "The Locked Lodge game";
      canvas.replaceWith(frame);
      if (loading) loading.hidden = true;
      return;
    }

    // Render at 1 pixel per CSS pixel. On Retina screens the default is 2,
    // which draws 4 times as many pixels and made the game stutter.
    build.config.devicePixelRatio = 1;
    build.config.showBanner = (msg, type) => {
      if (type === "error") console.error("[game] " + msg);
      else console.warn("[game] " + msg);
    };

    const script = document.createElement("script");
    script.src = build.loaderUrl;
    script.onload = () => {
      createUnityInstance(canvas, build.config, (progress) => {
        if (loading) loading.textContent = "Loading the lodge... " + Math.round(progress * 100) + "%";
      }).then((instance) => {
        game = instance;
        if (loading) loading.hidden = true;
        canvas.focus();
      }).catch((err) => {
        if (loading) loading.textContent = "The game couldn't start: " + err;
      });
    };
    script.onerror = () => { if (loading) loading.textContent = "The game files couldn't be loaded."; };
    document.body.appendChild(script);
    log("loading " + build.loaderUrl);
  }

  // When a scene loads, the game locks the mouse (Cursor.lockState = Locked).
  // Browsers only allow that right after a click or key press, and a scene
  // loads a moment after the Play click, so the browser refuses, and Unity
  // turns the refusal into an error pop-up that also exits full screen. This
  // catches the refusal and locks the mouse on the player's next click.
  // Every lock request is remembered until the lock really happens, because
  // browsers report a refusal in different ways (a rejected promise, a thrown
  // error, or only a "pointerlockerror" event in Safari).
  function makePointerLockSafe() {
    const original = Element.prototype.requestPointerLock;
    if (!original) return;
    let wantsLock = null; // element the game wants to lock, until it's locked
    let gameUnlocking = false; // true while the game itself is releasing the mouse

    Element.prototype.requestPointerLock = function (...args) {
      wantsLock = this;
      try {
        const result = original.apply(this, args);
        if (result && typeof result.catch === "function") {
          result.catch((e) => log("mouse lock refused (" + (e && e.name) + "), will retry on the next click"));
        }
        return result;
      } catch (e) {
        log("mouse lock refused (" + (e && e.name) + "), will retry on the next click");
      }
    };

    // Locked: nothing left to do. (Pressing Esc later unlocks it, and that
    // must not re-lock on the next click, or the pause menu can't be used.)
    document.addEventListener("pointerlockchange", () => {
      if (document.pointerLockElement) {
        wantsLock = null;
        log("mouse locked");
        return;
      }
      log("mouse unlocked");
      // The browser let go of the mouse by itself, almost always because the
      // player pressed Esc. The browser keeps that Esc press for itself, so
      // tell the game to open its pause menu (otherwise it takes two presses).
      if (!gameUnlocking && game) {
        try { game.SendMessage("GameHUD", "BrowserReleasedMouse"); } catch (e) { /* no HUD in this scene */ }
      }
      gameUnlocking = false;
    });
    document.addEventListener("pointerlockerror", () => log("mouse lock refused (pointerlockerror)"));

    // The game unlocked on purpose (menu, pause): stop trying to lock.
    const originalExit = Document.prototype.exitPointerLock;
    if (originalExit) {
      Document.prototype.exitPointerLock = function (...args) {
        if (wantsLock || document.pointerLockElement) log("game unlocked the mouse");
        if (document.pointerLockElement) gameUnlocking = true;
        wantsLock = null;
        return originalExit.apply(this, args);
      };
    }

    // The next click in the game is a user gesture, so the lock is allowed.
    canvas.addEventListener("mousedown", () => {
      if (wantsLock && !document.pointerLockElement) {
        log("click in the game: asking for the mouse lock again");
        wantsLock.requestPointerLock();
      }
    }, true);
  }
}

// 4. Footer year
const year = document.querySelector("#year");
if (year) year.textContent = new Date().getFullYear();
