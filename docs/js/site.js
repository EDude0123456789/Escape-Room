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

// 3. Game page: fullscreen button and a "still loading?" hint
const frame = document.querySelector("#game-frame");
const fullscreenBtn = document.querySelector("#fullscreen-btn");
if (frame && fullscreenBtn) {
  const player = frame.parentElement;

  // Our button toggles full screen on and off.
  fullscreenBtn.addEventListener("click", () => {
    if (document.fullscreenElement || document.webkitFullscreenElement) {
      if (document.exitFullscreen) document.exitFullscreen();
      else if (document.webkitExitFullscreen) document.webkitExitFullscreen();
      return;
    }
    if (player.requestFullscreen) player.requestFullscreen();
    else if (player.webkitRequestFullscreen) player.webkitRequestFullscreen();
    frame.focus();
  });

  // Unity's page has its own full screen button. Inside our iframe it throws
  // "InvalidStateError" (the page is already full screen), so hide it and
  // use ours. Done here, not in docs/game, so it survives every rebuild.
  function hideUnityFullscreenButton() {
    try {
      const doc = frame.contentDocument;
      if (!doc || !doc.head || doc.getElementById("site-overrides")) return;
      const style = doc.createElement("style");
      style.id = "site-overrides";
      // Also make the game fill the whole frame. Unity's page draws a fixed
      // 1280x720 game with a footer under it, which left black borders
      // (most visible in full screen).
      style.textContent = [
        "html, body { margin: 0; width: 100%; height: 100%; overflow: hidden; background: #000; }",
        "#unity-container, #unity-container.unity-desktop { position: fixed !important; inset: 0 !important;",
        "  left: 0 !important; top: 0 !important; transform: none !important; width: 100% !important; height: 100% !important; }",
        "#unity-canvas { width: 100% !important; height: 100% !important; display: block; }",
        "#unity-footer, #unity-fullscreen-button { display: none !important; }",
      ].join("\n");
      doc.head.appendChild(style);
    } catch (e) {
      // Different origin: nothing we can change.
    }
  }

  // When a scene loads, the game locks the mouse (Cursor.lockState = Locked).
  // Browsers only allow that right after a click or key press, and a scene
  // loads a moment after the Play click, so the browser refuses. Unity turns
  // that refusal into an error pop-up, and the pop-up also kicks the page out
  // of full screen. Here we quietly catch the refusal instead, and lock the
  // mouse on the player's next click inside the game.
  //
  // Browsers report a refusal in different ways (a rejected promise, a thrown
  // error, or only a "pointerlockerror" event in Safari), so we don't wait for
  // the refusal: every lock request is remembered until the lock really happens.
  //
  // This function is not run here: its text is copied into a <script> inside
  // the game's page and runs there. Safari refuses a mouse lock that is asked
  // for by code from another page (WrongDocumentError), so the helper has to
  // live in the game's own page.
  function gamePagePointerLockHelper() {
    if (window.__sitePointerLockHelper) return;
    window.__sitePointerLockHelper = true;

    const proto = Element.prototype;
    const original = proto.requestPointerLock;
    if (!original) return;
    let wantsLock = null; // element the game wants to lock, until it's locked

    // Messages starting with [site] show in the browser's JavaScript
    // console, to help track down mouse lock problems.
    const log = (msg) => console.info("[site] " + msg);

    proto.requestPointerLock = function (...args) {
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
      if (document.pointerLockElement) wantsLock = null;
      log(document.pointerLockElement ? "mouse locked" : "mouse unlocked");
    });
    document.addEventListener("pointerlockerror", () => log("mouse lock refused (pointerlockerror)"));

    // The game unlocked on purpose (menu, pause): stop trying to lock.
    const originalExit = Document.prototype.exitPointerLock;
    if (originalExit) {
      Document.prototype.exitPointerLock = function (...args) {
        if (wantsLock || document.pointerLockElement) log("game unlocked the mouse");
        wantsLock = null;
        return originalExit.apply(this, args);
      };
    }

    // The next click in the game is a user gesture, so the lock is allowed.
    document.addEventListener("mousedown", () => {
      if (wantsLock && !document.pointerLockElement) {
        log("click in the game: asking for the mouse lock again");
        wantsLock.requestPointerLock();
      }
    }, true);
  }

  // Puts the helper above into the game's page.
  function makePointerLockSafe() {
    try {
      const win = frame.contentWindow;
      if (!win || win.location.href === "about:blank" || win.__sitePointerLockHelper) return;
      const doc = win.document;
      const script = doc.createElement("script");
      script.textContent = "(" + gamePagePointerLockHelper.toString() + ")();";
      (doc.head || doc.documentElement).appendChild(script);
    } catch (e) {
      // Different origin: nothing we can change.
    }
  }

  function patchGame() {
    hideUnityFullscreenButton();
    makePointerLockSafe();
  }

  // Give keyboard focus to the game once it loads so WASD works right away
  frame.addEventListener("load", () => {
    patchGame();
    frame.focus();
  });
  if (frame.contentDocument && frame.contentDocument.readyState === "complete") {
    patchGame();
  }
}

// 4. Footer year
const year = document.querySelector("#year");
if (year) year.textContent = new Date().getFullYear();
