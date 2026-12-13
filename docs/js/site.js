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
  fullscreenBtn.addEventListener("click", () => {
    const player = frame.parentElement;
    if (player.requestFullscreen) player.requestFullscreen();
    else if (player.webkitRequestFullscreen) player.webkitRequestFullscreen();
    frame.focus();
  });

  // Give keyboard focus to the game once it loads so WASD works right away
  frame.addEventListener("load", () => frame.focus());
}

// 4. Footer year
const year = document.querySelector("#year");
if (year) year.textContent = new Date().getFullYear();
