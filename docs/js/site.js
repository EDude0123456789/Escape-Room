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

  // Give keyboard focus to the game once it loads so WASD works right away
  frame.addEventListener("load", () => {
    hideUnityFullscreenButton();
    frame.focus();
  });
  if (frame.contentDocument && frame.contentDocument.readyState === "complete") {
    hideUnityFullscreenButton();
  }
}

// 4. Footer year
const year = document.querySelector("#year");
if (year) year.textContent = new Date().getFullYear();
