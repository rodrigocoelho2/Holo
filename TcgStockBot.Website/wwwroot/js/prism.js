/* Holo — Prism: the motion of the whole site. The light behind the pages, the sealed boxes drawn in 3D, shared elements
   that travel between two screens, prices that roll, and boxes that follow the pointer. Nothing here holds data, and
   everything stands still when the system asks for reduced motion. Loaded before every other script. */
const Prism = (() => {
  "use strict";
  const root = document.documentElement;
  const calmQuery = window.matchMedia ? window.matchMedia("(prefers-reduced-motion: reduce)") : null;
  const calm = () => Boolean(calmQuery?.matches);

  /* ----- the light: it rests when the tab is hidden, and after 20 seconds without a touch (kind to the battery) ----- */

  const REST_AFTER = 20000;
  let restTimer = 0;
  const rest = () => root.setAttribute("data-light", "still");
  function wake() {
    clearTimeout(restTimer);
    if (document.hidden) return rest();
    if (root.getAttribute("data-light") !== "moving") root.setAttribute("data-light", "moving");
    restTimer = setTimeout(rest, REST_AFTER);
  }
  document.addEventListener("visibilitychange", wake);
  window.addEventListener("scroll", () => root.toggleAttribute("data-scrolled", window.scrollY > 6), { passive: true });
  for (const type of ["pointerdown", "keydown", "scroll", "pointermove"]) window.addEventListener(type, wake, { passive: true });
  wake();

  /** Where the light comes from on each page: left (vw), top (px) and turn (deg). It travels when the page changes. */
  const LIGHTS = { products: [14, -60, -34], product: [50, 270, 180], watched: [50, 240, 180], radar: [-6, 240, -78], watch: [50, -150, 0], decide: [50, -150, 0], stores: [-6, 240, -78], settings: [14, -60, -34] };
  function turnLight(view) {
    let [x, y, turn] = LIGHTS[view] || [96, -80, 30];
    if (turn === 180 && window.innerWidth > 1100) x = 33;     // behind the box, which sits on the left on a wide screen
    root.style.setProperty("--fan-x", `${x}vw`);
    root.style.setProperty("--fan-y", `${y}px`);
    root.style.setProperty("--fan-turn", `${turn}deg`);
  }

  /* ----- sealed boxes ----- */

  const COLOURS = [["#3fb38f", "#12594f", "#0d3f39"], ["#5b5a86", "#24223f", "#17162b"], ["#5f95e6", "#24489c", "#1a3575"], ["#f2b84b", "#c9672a", "#93471a"],
    ["#c58bdc", "#6d4bb0", "#4c337f"], ["#ef7a5a", "#a72f3f", "#7a202f"], ["#4fb9d8", "#1f6a9e", "#164c74"], ["#e06a8c", "#8a2456", "#64193f"],
    ["#8ccf7d", "#2f7d5b", "#215a42"], ["#f08fb0", "#a83c78", "#7a2a57"], ["#7f8fd6", "#36408f", "#262e69"], ["#58bfa3", "#1f6a6d", "#154c4e"]];
  const EMBLEMS = ["M50 12L90 84H10zM50 40L68 72H32z", "M22 22h22v22H22zM56 22h22v22H56zM22 56h22v22H22zM56 56h22v22H56z", "M50 8l11 31 31 11-31 11-11 31-11-31L8 50l31-11z",
    "M50 8l37 21v42L50 92 13 71V29zM50 8v84M13 29l74 42M87 29L13 71", "M6 36c14-16 30-16 44 0s30 16 44 0M6 58c14-16 30-16 44 0s30 16 44 0M6 80c14-16 30-16 44 0s30 16 44 0",
    "M50 32a18 18 0 1 0 0 36 18 18 0 0 0 0-36zM50 6v12M50 82v12M6 50h12M82 50h12M19 19l8 8M73 73l8 8M81 19l-8 8M27 73l-8 8", "M50 14a36 36 0 1 0 0 72 36 36 0 0 0 0-72zM50 32a18 18 0 1 0 0 36 18 18 0 0 0 0-36z",
    "M50 92V40M50 62C20 62 14 40 14 22c24 0 36 12 36 34 0-22 12-34 36-34 0 18-6 40-36 40"];
  function hash(text) {
    let value = 7;
    for (const character of String(text || "")) value = (value * 31 + character.codePointAt(0)) >>> 0;
    return (value ^ (value >>> 11)) >>> 0;
  }

  /** A sealed box in 3D: shape is etb, box, bun, deck or bli; the name picks its colours and emblem. */
  function box(shape, name, label = "") {
    const seed = hash(name);
    const [a, b, c] = COLOURS[seed % COLOURS.length];
    const element = document.createElement("span");
    element.className = `bx ${shape}`;
    element.setAttribute("aria-hidden", "true");
    element.style.cssText = `--a:${a};--b:${b};--c:${c}`;
    element.innerHTML = `<i class="tp"></i><i class="sd"></i><i class="fr"><em></em><svg viewBox="0 0 100 100"><path d="${EMBLEMS[(seed >>> 5) % EMBLEMS.length]}"/></svg><b></b><u></u></i>`;
    element.querySelector("b").textContent = label;
    return element;
  }

  /** Lets the box (or photo) inside an element follow the pointer. */
  function tilt(area, selector = ".bx, .art.has-photo") {
    const target = () => area.querySelector(selector);
    const move = (event) => {
      const element = target();
      if (!element || calm()) return;
      const frame = area.getBoundingClientRect();
      element.classList.add("live");
      element.style.setProperty("--ty", String(((event.clientX - frame.left) / frame.width - 0.5) * 62));
      element.style.setProperty("--tx", String(-((event.clientY - frame.top) / frame.height - 0.5) * 26));
    };
    const settle = () => {
      const element = target();
      if (!element) return;
      element.classList.remove("live");
      element.style.setProperty("--ty", "0");
      element.style.setProperty("--tx", "0");
    };
    area.addEventListener("pointermove", move);
    area.addEventListener("pointerleave", settle);
    area.addEventListener("pointercancel", settle);
    return area;
  }

  /* ----- shared elements: remember where each one is, change the page, let it travel from there ----- */

  const places = new Map();                                // "hero:key" or "flip:key" → { rect, at }
  const KEEP = 2500;                                       // a product page loads for a moment: its photo still arrives
  const keyOf = (element) => (element.dataset.hero ? `hero:${element.dataset.hero}` : `flip:${element.dataset.flip}`);
  const inSight = (rect) => rect.width > 0 && rect.bottom > 0 && rect.top < window.innerHeight;

  function remember(container) {
    if (calm()) return;
    const at = performance.now();
    for (const [key, place] of places) if (at - place.at > KEEP) places.delete(key);
    for (const element of container.querySelectorAll("[data-hero], [data-flip]")) {
      const rect = element.getBoundingClientRect();
      if (inSight(rect)) places.set(keyOf(element), { rect, at });
    }
  }

  function travel(container) {
    if (calm() || places.size === 0) return;
    for (const element of container.querySelectorAll("[data-hero], [data-flip]")) {
      const key = keyOf(element);
      const from = places.get(key)?.rect;
      if (!from) continue;
      places.delete(key);
      const to = element.getBoundingClientRect();
      if (!inSight(to)) continue;
      const hero = Boolean(element.dataset.hero);
      const dx = from.left + from.width / 2 - to.left - to.width / 2;
      const dy = from.top + from.height / 2 - to.top - to.height / 2;
      const scale = hero ? from.width / to.width : 1;
      if (Math.abs(dx) + Math.abs(dy) < 2 && Math.abs(scale - 1) < 0.02) continue;
      element.animate([{ transform: `translate(${dx}px, ${dy}px) scale(${scale})`, zIndex: 5 }, { transform: "none", zIndex: 5 }],
        { duration: hero ? 620 : 520, easing: "cubic-bezier(0.22, 1.12, 0.32, 1)" });
    }
  }

  /** Changes a list in place and lets its items glide to their new spots. */
  function glide(container, change) {
    remember(container);
    change();
    travel(container);
  }

  /* ----- prices that roll: <span data-roll="69.9" data-roll-key="…"> ----- */

  const shown = new Map();
  function roll(container, entering, format) {
    const jobs = [];
    for (const element of container.querySelectorAll("[data-roll]")) {
      const to = Number(element.dataset.roll);
      if (!Number.isFinite(to)) continue;
      const before = shown.get(element.dataset.rollKey);
      const from = entering ? to * 0.72 : before ?? to;
      shown.set(element.dataset.rollKey, to);
      if (from !== to && !calm()) jobs.push({ element, from, to });
    }
    if (jobs.length === 0) return;
    const start = performance.now();
    const paint = (now) => {
      const progress = Math.min(1, Math.max(0, (now - start) / 750));
      const eased = 1 - (1 - progress) ** 4;
      for (const { element, from, to } of jobs) element.textContent = format(progress === 1 ? to : from + (to - from) * eased);
      if (progress < 1) requestAnimationFrame(paint);
    };
    paint(start);
  }

  return { box, tilt, remember, travel, glide, roll, turnLight, calm };
})();
