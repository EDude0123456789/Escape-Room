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
      style.textContent = "#unity-fullscreen-button { display: none !important; }";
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
  function makePointerLockSafe() {
    try {
      const win = frame.contentWindow;
      if (!win || !win.Element || win.location.href === "about:blank") return;

      const proto = win.Element.prototype;
      const original = proto.requestPointerLock;
      if (!original || original.isSiteSafe) return; // missing, or already done
      let retryTarget = null; // element that still wants the lock

      proto.requestPointerLock = function (...args) {
        const target = this;
        try {
          const result = original.apply(target, args);
          if (result && typeof result.catch === "function") {
            result.catch(() => { retryTarget = target; });
          }
          return result;
        } catch (e) {
          retryTarget = target; // older browsers throw instead
        }
      };
      proto.requestPointerLock.isSiteSafe = true;

      // Lock worked, or the game unlocked on purpose: stop retrying.
      win.document.addEventListener("pointerlockchange", () => {
        if (win.document.pointerLockElement) retryTarget = null;
      });
      const originalExit = win.Document.prototype.exitPointerLock;
      if (originalExit) {
        win.Document.prototype.exitPointerLock = function (...args) {
          retryTarget = null;
          return originalExit.apply(this, args);
        };
      }

      // The next click in the game is a user gesture, so the lock is allowed.
      win.document.addEventListener("mousedown", () => {
        if (retryTarget && !win.document.pointerLockElement) {
          const target = retryTarget;
          retryTarget = null;
          target.requestPointerLock();
        }
      }, true);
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
