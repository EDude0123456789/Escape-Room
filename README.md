# The Locked Lodge

**Play it here:** https://edude0123456789.github.io/Escape-Room/

A 3D escape room and mountain maze game made in Unity, published as a website you can play in the browser.

![The lodge](docs/images/lodge-overview.jpg)

## About this project (reused from another course)

**This game was not originally made for Web Development.** I built The Locked Lodge as my final project for **CSCI 204: Game Programming** (Fall 2026). My **CSCI 331: Web Development** professor approved reusing it for this course's final project, on the condition that this README explains that and how I did it.

| Made for Game Programming (CSCI 204) | New work for Web Development (CSCI 331) |
| --- | --- |
| The Unity game: lodge model (Blender), four puzzles, characters and animation, the Terrain maze, saving, menus, sound | The website in `docs/` (HTML, CSS, JavaScript, written by hand) |
| | Exporting the game as a WebGL build that runs in a browser |
| | Setting the build up to work on GitHub Pages |
| | This GitHub repository and hosting with GitHub Pages |

## How I put the game on the web

1. **Set up the repository.** I put the whole project (the Unity project, the Blender files and the website) in one Git repository. A Unity `.gitignore` keeps out the large folders Unity rebuilds on its own, like `Library/` and `Temp/`.
2. **Built the game for WebGL.** Unity's WebGL platform compiles the game to WebAssembly and JavaScript, which browsers can run without plugins. I added a small editor script (`Assets/Editor/WebGLBuilder.cs`) that adds a **Web > Build Game for Website** menu, so one click builds the game into `docs/game/`.
3. **Made the build work on GitHub Pages.** Unity compresses WebGL files, and normally the web server tells the browser so with a `Content-Encoding` header. GitHub Pages can't set that header, so I turned on Unity's **Decompression Fallback** (with Gzip compression). The game then unpacks its own files in the browser.
4. **Wrote a website around the game.** The `docs/` folder has four pages: Home, Play, How to Play and About. The Play page starts the Unity build on its own `<canvas>` (`docs/js/site.js` reads the build's file names from Unity's generated `game/index.html`) and has a full-screen button that toggles full screen on and off. Nothing in `docs/game/` is edited, so every rebuild just works.
5. **Hid the Quit button on the web.** A browser game can't close itself, so Unity's `Application.Quit()` does nothing there. `Assets/Scripts/HideQuitOnWeb.cs` hides the Quit button only in the WebGL build (players just close the tab). It finds the button by name or label when each scene loads, so it needs no setup in the scenes. The Editor and desktop builds still show the button.
6. **Published with GitHub Pages.** In the repository settings, GitHub Pages serves the `docs/` folder of the `main` branch. Every push updates the live site.

### Problems I ran into

- **Full screen crashed the game.** The Play page has a Full screen button, but Unity's own page inside the iframe has one too. Clicking Unity's button while the page was already full screen stopped the game with `InvalidStateError: The object is in an invalid state.` A page that is already full screen can't ask to go full screen again from inside an iframe. I fixed it in `docs/js/site.js`: once the game loads, the script hides Unity's button, and the site's button now toggles full screen on and off. Because the fix is in the site and not in `docs/game/`, rebuilding the game doesn't undo it. (Later the game moved out of the iframe altogether, see the mouse lock problem below.)
- **The Quit button made no sense in a browser.** `Application.Quit()` does nothing in WebGL, because a web page can't close its own tab, so clicking Quit did nothing. I added `HideQuitOnWeb.cs`, which hides the Quit button only in the web build, and changed the Play page to tell players to just close the tab.
- **Clicking Play crashed the game and left full screen.** When the lodge scene loaded, the game locked the mouse (`Cursor.lockState = CursorLockMode.Locked`). Browsers only let a page lock the mouse right after a click or key press, and the scene finishes loading a moment after the Play click, so the browser refused with `NotAllowedError: Pointer lock requires a user gesture`. Unity showed that as an error pop-up, and the pop-up also pushed the page out of full screen. I fixed it in `docs/js/site.js`: it catches the browser's refusal so no error appears, then locks the mouse on the next click inside the game. My first version of the fix only retried when the browser rejected the lock with an error, but Safari-based browsers report it differently, so the mouse never locked and I couldn't look around. Now the script remembers every lock request until the lock actually happens, whichever way the browser says no. Like the full screen fix, it lives in the site, so it needed no Unity rebuild.
- **`git push` wouldn't take my password.** GitHub stopped accepting account passwords for Git over HTTPS, so pushing the Unity project failed at the password prompt. The fix was to sign in with a personal access token (GitHub Settings > Developer settings > Personal access tokens) and paste it where Git asks for the password. macOS Keychain remembers it after that.
- **Unity build files ended up in my first commit.** Building for the web made Unity write Burst output to `Escape Room (Final)/Data/`, and my IDE made a `.slnx` file and a `mono_crash` log. None of them are part of the game, and Unity remakes them, so I removed them from the repository and added them to `.gitignore`.
- **Black borders around the game in full screen.** Unity's web page draws the game at a fixed 1280x720 with a footer under it, so in full screen the game sat in the middle of a black screen. `docs/js/site.js` now restyles Unity's page once it loads so the game canvas fills the whole frame, and the Play page drops its border in full screen. Unity sizes its rendering to the canvas, so the picture stays sharp.
- **The lodge camera was stuck under the floor in the browser.** In the web build the view never moved, even though footsteps played and Lola could catch me, so the player was moving. It turned out `AJ.fbx` had a camera exported inside the model, and Unity imported it. In the Editor my player camera happened to draw on top, but in the browser AJ's camera won, so I was looking through a camera under the floor that only moved when AJ did. I turned off **Import Cameras** for every model, and `ImportOptimizer.cs` now does it automatically on import, so the player's camera is the only one in the lodge. Because a camera can also stay saved in a scene, I added `StrayCameraGuard.cs`, which turns off any extra camera (anything not tagged MainCamera that isn't drawing a minimap texture) every time a scene loads.
- **The mouse wouldn't lock in Safari.** In the lodge the cursor stayed free, so it could reach the Dock and the window bar instead of only turning the camera. I added logging to the browser console, and it showed Safari refusing every lock with `WrongDocumentError`. My first idea was that the `<iframe>` was the problem, so the Play page no longer uses one: `site.js` reads the build's file names from Unity's `game/index.html` and starts the game on a `<canvas>` in the Play page itself (which also means rebuilding the game never needs website changes). But Unity's own page, with no iframe at all, didn't lock the mouse in Safari or DuckDuckGo either, while Chrome locked it right away. So this is a limit of Safari-based browsers with Unity games, not a bug in my game, and the Play and How to Play pages now recommend Chrome or another Chromium browser.
- **Lag spikes.** The game stuttered in Safari and DuckDuckGo but ran smoothly in Chrome. To help on every browser, the Play page now starts the game at 1 pixel per screen pixel instead of Unity's default of 2 on a Retina Mac (4 times fewer pixels to draw). I also stopped two scripts from doing work every frame or every second: Lola's line-of-sight check made garbage every frame, and my Quit-button script searched the whole scene every second.
- **Esc took two presses to pause.** In a browser, the first Esc press is used by the browser itself to release the mouse (and leave full screen), so the game never saw it and a second press was needed to open the pause menu. Now `site.js` notices when the browser releases the mouse on its own (as opposed to the game releasing it for a note or puzzle) and calls `GameHUD.BrowserReleasedMouse()` through Unity's `SendMessage`, which opens the pause menu straight away. That fixed the lodge, but outdoors it still took two presses, because the mouse isn't locked there, so Esc only left full screen and nothing told the game. Now the site also sends `BrowserLeftFullscreen` to `GameHUD` whenever full screen ends by itself (not from the site's Full screen button), which pauses the outdoor area on one press too.
- **Progress didn't save after a refresh.** On the web, refreshing the page wiped my unlocked level and settings. The save system wrote an encrypted file to `Application.persistentDataPath`, but a browser has no real disk. Unity keeps that folder in memory and only copies it to the browser's storage now and then, so the save was gone before it was ever stored. I changed `SaveSystem.cs` so the web build keeps the same encrypted save in `PlayerPrefs` and calls `PlayerPrefs.Save()` after every save. On WebGL that writes straight to the browser's IndexedDB. The desktop and Editor builds still use the file.

## Website features

- Responsive layout that works on phones and desktops, with a menu button on small screens
- Screenshot gallery with a pop-up viewer built on the HTML `<dialog>` element
- Embedded game with a full-screen button
- Accessible: skip link, alt text on every image, keyboard-friendly navigation, reduced-motion support
- No frameworks or libraries, just HTML, CSS and JavaScript

## How to play

| Lodge (first person) | |
| --- | --- |
| Move | WASD or arrow keys |
| Sprint | Left Shift |
| Interact | E or left-click |
| Inventory mode | Tab |
| Select item | 1 to 9 |
| Pause | Esc |

| Mountain maze (third person) | |
| --- | --- |
| Walk | Left-click the ground |
| Use or pick up | Left-click the object |
| Orbit camera | Hold right mouse button and drag |
| Zoom | Mouse wheel |

Find four items and solve four puzzles before the timer runs out to escape the lodge. Then cross the maze, collect firewood and light the furnace to send a smoke signal.

## Repository layout

```
.
├── docs/                 The website (GitHub Pages serves this folder)
│   ├── index.html        Home
│   ├── play.html         Play page (embeds the game)
│   ├── how-to-play.html  Controls and goals
│   ├── about.html        About the project
│   ├── css/style.css
│   ├── js/site.js
│   ├── images/           Screenshots
│   └── game/             Unity WebGL build (made by Web > Build Game for Website)
├── Escape Room (Final)/  The Unity project (Assets, Packages, ProjectSettings)
├── Blender Files/        Blender models of the lodge and props
├── .gitignore
└── .gitattributes
```

## Run it yourself

- **Play online:** use the link at the top.
- **Open the Unity project:** clone this repo and open the `Escape Room (Final)` folder in Unity Hub (Unity 6000.5.10f1).
- **Preview the website locally:** a WebGL game won't load from a double-clicked file. From the `docs/` folder run `python3 -m http.server 8000`, then open http://localhost:8000.

## Credits

- Game design, programming and website: Eli Martin
- Character models and animations: [Mixamo](https://www.mixamo.com/) (Remy, Lola, The Boss)
- Engine: [Unity](https://unity.com/). Lodge model: made in [Blender](https://www.blender.org/)
- Sounds and trees: made for this project
