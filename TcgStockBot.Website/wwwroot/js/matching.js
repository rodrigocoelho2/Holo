"use strict";

/* ==========================================================================
   Matching: why a result shows or is hidden, "Not this" / "This is right", the "You decide" page (what is in doubt,
   what was taught, the sets learned from the stores) and the set picker.
   ========================================================================== */

/* ----- Reasons ----- */

/** One reason in words. */
function reasonText({ code, detail, proof }) {
  switch (code) {
    case "Game":
      switch (proof) {
        case "Named": return `The title names the game: ${detail}`;
        case "Set": return `“${detail}” is a set of this game`;
        case "Code": return `Has a set code of this game: ${detail}`;
        case "Learned": return `Several stores use “${detail}” only for this game`;
        case "Character": return `“${detail}” is a deck of this game`;
        default: return `Only this game has this format: ${detail}`;
      }
    case "Set": return `Set: ${detail}`;
    case "Format": return `Type: ${detail}`;
    case "Language": return `Language: ${detail}`;
    case "LanguageNotSaid": return "The title doesn't say the language";
    case "Approved": return "You said it is right";
    case "OtherGame": return `Another game: ${detail}`;
    case "NoGame": return "Nothing says which game it is";
    case "OtherFormat": return detail === "Other" ? "Not a type you watch" : `Another type: ${detail}`;
    case "OtherSet": return detail ? `Another set: ${detail}` : "Doesn't say the set";
    case "OtherLanguage": return `Another language: ${detail || "not said"}`;
    case "NotAProduct": return detail ? `Not a sealed product: “${detail}”` : "Not a sealed product";
    case "MissingWord": return `Missing “${detail}”`;
    case "ExcludedWord": return `Has “${detail}”`;
    case "Taught": return detail ? `You said not this: “${detail}”` : "You said not this";
    case "LocalSetName": return `Translated set name (“${detail}”) and no language`;
    case "Lot": return "Looks like several products together";
    case "Draft": return "Unfinished store page (“copy of”)";
    case "Damaged": return "The box is damaged";
    case "PriceTooLow": return `Too cheap to be a ${detail}`;
    case "TitleCut": return "The store cuts the title short, so the set or the format isn't sure";
    case "SetUnknown": return `${detail} of a set Holo doesn't know`;
    case "PriceFarBelow": return `Far below the usual ${money(Number(detail))}`;
    default: return code;
  }
}

/** The hidden results are grouped by these. */
const HIDDEN_GROUPS = {
  OtherGame: "Another game", NoGame: "No game in the title", OtherFormat: "Another type", OtherSet: "Another set", OtherLanguage: "Another language",
  NotAProduct: "Accessories, single cards and the like", MissingWord: "Missing a word you asked for", ExcludedWord: "Has a word you excluded", Taught: "You said “not this”",
};

const HIDDEN_OUTCOMES = new Set(["MissingKeyword", "ExcludedKeyword", "OtherGame", "OtherKind", "OtherSet", "NotAProduct", "NotEnglish", "NotJapanese", "NotThis"]);
const isHidden = (listing) => HIDDEN_OUTCOMES.has(listing.outcome);
const isDoubt = (listing) => listing.outcome === "Review";

/** "Why it shows" / "Why it's hidden", folded, with the two answers inside. task null = every watch. */
function whyBox(listing, task, label = null) {
  const reasons = listing.reasons || [];
  if (!reasons.length) return null;
  return h("details", { class: "why" },
    h("summary", {}, label || (isHidden(listing) ? "Why it's hidden" : isDoubt(listing) ? "Why it's in doubt" : "Why it shows")),
    h("ul", {}, reasons.map((reason) => h("li", {}, reasonText(reason)))),
    h("div", { class: "why-actions" }, answerButtons(listing, task)));
}

/** "Not this" and / or "This is right", whichever the result doesn't already have. */
function answerButtons(listing, task) {
  return [
    isHidden(listing) || isDoubt(listing) ? button("This is right", { iconName: "check", kind: "small", onClick: () => teachRight(listing, task) }) : null,
    isHidden(listing) ? null : button("Not this", { iconName: "close", kind: "small", onClick: () => openNotThis(listing, task) }),
  ];
}

/* ----- Teaching ----- */

const lessonRequest = (listing, extra) => ({
  answer: "NotThis", scope: "Listing", stockTaskId: null, storeName: listing.storeName, title: listing.title, url: listing.url,
  imageUrl: listing.imageUrl || null, words: "", inStock: Boolean(listing.inStock ?? listing.currentInStock), ...extra,
});

/** Saves a lesson and shows its effect: the bot judges the last results again right away. */
async function teach(request, message) {
  try {
    await post("/lesson/save", request);
    toast(message, "success");
    await afterTeaching();
    return true;
  } catch (error) {
    toast(errorText(error), "error");
    return false;
  }
}

async function afterTeaching() {
  await Promise.all([loadLessons(), refresh()]);
  if (state.route.view === "products") loadCatalog();
  if (state.route.view === "product") { await loadCatalog(); await loadFicha(state.route.param, { quiet: true }); }
  renderChrome();
  renderView(true);
}

const teachRight = (listing, task) => teach(lessonRequest(listing, { answer: "Right", stockTaskId: isDoubt(listing) ? null : task?.id || null }), "Got it: it shows from now on");

/** "Not this": only this product, or everything with some words of its title. */
function openNotThis(listing, task) {
  const backdrop = document.getElementById("modal");
  const draft = { scope: "Listing", words: [], everywhere: true };
  const words = [...new Set(wordsOf(listing.title))].filter((word) => word.length > 1);
  const close = () => { backdrop.classList.remove("open"); backdrop.replaceChildren(); };
  // Only words that follow each other in the title make a phrase.
  const phrase = () => words.filter((word) => draft.words.includes(word)).join(" ");
  const follows = () => ` ${wordsOf(listing.title).join(" ")} `.includes(` ${phrase()} `);

  const save = async () => {
    const byWords = draft.scope === "Words";
    if (byWords && (!phrase() || !follows())) { toast(phrase() ? "Pick words that are next to each other in the title." : "Pick at least one word.", "error"); return; }
    close();
    await teach(lessonRequest(listing, { scope: draft.scope, words: byWords ? phrase() : "", stockTaskId: task && !draft.everywhere ? task.id : null }),
      byWords ? `Hidden: everything with “${phrase()}”` : "Hidden");
  };

  const render = () => {
    backdrop.replaceChildren(h("div", { class: "modal wide", role: "dialog", "aria-modal": "true", "aria-label": "Not this" },
      h("h2", {}, "Not this"),
      h("p", {}, `“${listing.title}” · ${listing.storeName}`),
      segmented([["Listing", "Only this product"], ["Words", "Everything with these words"]], draft.scope, (value) => { draft.scope = value; if (value === "Words" && task) draft.everywhere = false; render(); }, "What to hide"),
      draft.scope === "Words"
        ? h("div", { class: "store-picks", role: "group", "aria-label": "Words of the title" }, words.map((word) => {
          const on = draft.words.includes(word);
          return h("button", {
            type: "button", class: `pick-chip ${on ? "on" : ""}`, "aria-pressed": on ? "true" : "false",
            onclick: () => { draft.words = on ? draft.words.filter((item) => item !== word) : [...draft.words, word]; render(); },
          }, word);
        }))
        : h("p", { class: "muted small" }, "This page, and the same title in any other store."),
      task ? segmented([["all", "In every watch"], ["one", `Only in “${task.name}”`]], draft.everywhere ? "all" : "one", (value) => { draft.everywhere = value === "all"; }, "Where") : null,
      h("p", { class: "muted small" }, "You can undo it in You decide › What you taught."),
      h("div", { class: "modal-buttons" }, button("Cancel", { kind: "ghost", onClick: close }), button("Hide it", { kind: "primary", onClick: save }))));
  };
  backdrop.onclick = (event) => { if (event.target === backdrop) close(); };
  render();
  backdrop.classList.add("open");
  backdrop.querySelector(".modal button")?.focus();
}

/* ----- Data ----- */

async function loadLessons() {
  try {
    state.lessons = await api("/lesson/list");
  } catch {
    state.lessons = state.lessons || [];
  }
}

async function loadSets() {
  try {
    state.sets = await api("/set/list");
  } catch {
    state.sets = state.sets || [];
  }
}

/** What is in doubt now: in stock only, each product page once, cheapest first. */
function doubts() {
  const byUrl = new Map();
  for (const report of searches()) {
    const task = findTask(report.stockTaskId);
    if (!task || !task.enabled || !report.succeeded) continue;
    for (const listing of report.listings) {
      if (!isDoubt(listing) || !listing.inStock) continue;
      const key = `${report.storeName}|${listing.url}`;
      if (!byUrl.has(key)) byUrl.set(key, { ...listing, storeName: report.storeName, task });
    }
  }
  return [...byUrl.values()].sort(byPrice);
}

/* ----- You decide ----- */

RENDERERS.decide = function viewDecide() {
  if (!state.lessons) loadLessons().then(() => renderView(true));
  if (!state.sets) loadSets().then(() => renderView(true));
  const open = doubts();
  const taught = (state.lessons || []).filter((lesson) => !lesson.undoneAt);
  const learned = (state.sets || []).filter((set) => set.learned);
  const tab = state.decideTab;

  return [
    pageHead("You decide", "What the bot isn't sure about waits here, without an alert. Your answer counts for every check from now on."),
    h("div", { class: "toolbar wrap" },
      segmented([["doubts", "In doubt", open.length], ["taught", "What you taught", taught.length], ["sets", "New sets learned", learned.filter((set) => !set.rejected).length]],
        tab, (value) => { state.decideTab = value; renderView(true); }, "What to see")),
    tab === "taught" ? taughtList() : tab === "sets" ? learnedList(learned) : doubtList(open),
  ];
};

function doubtList(open) {
  if (!open.length) return h("div", { class: "card soft" }, emptyState("check", "Nothing to decide.", "When a store has something odd (a translated set name, a lot, an absurd price), it shows up here."));
  return h("ul", { class: "result-rows card" }, open.map((listing) => h("li", { class: "result-row decide-row" },
    productArt({ imageUrl: listing.imageUrl, game: listing.task.game, title: listing.title, query: listing.task.searchQuery, size: "thumb" }),
    h("div", { class: "result-text" },
      externalLink(listing.url, listing.title, "result-title"),
      h("div", { class: "result-meta" }, `${listing.storeName} · ${listing.kindLabel} · ${GAMES[gameKey(listing.task.game)]}`),
      h("ul", { class: "doubts" }, (listing.reasons || []).map((reason) => h("li", {}, reasonText(reason))))),
    h("div", { class: "result-price" }, h("span", { class: "mono price" }, money(listing.price)), msrpPill(listing.price, listing.msrp)),
    h("div", { class: "decide-actions" },
      button("Yes, show it", { iconName: "check", kind: "primary small", onClick: () => teachRight(listing, listing.task) }),
      button("Not this", { iconName: "close", kind: "small", onClick: () => openNotThis(listing, listing.task) })))));
}

function taughtList() {
  const lessons = state.lessons || [];
  if (!lessons.length) return h("div", { class: "card soft" }, emptyState("check", "You haven't taught anything yet.", "Use “Not this” or “This is right” on any result."));
  const undo = async (lesson, undone) => {
    try {
      await post("/lesson/undo", { id: lesson.id, undone });
      toast(undone ? "Undone" : "It counts again", "success");
      await afterTeaching();
    } catch (error) {
      toast(errorText(error), "error");
    }
  };
  return h("ul", { class: "result-rows card" }, lessons.map((lesson) => {
    const task = lesson.stockTaskId ? findTask(lesson.stockTaskId) : null;
    const what = lesson.scope === "Words" ? `Everything with “${lesson.words}”` : lesson.title;
    return h("li", { class: `result-row ${lesson.undoneAt ? "undone" : ""}` },
      h("span", { class: `verdict ${lesson.answer === "Right" ? "accent" : "red"}` }, lesson.answer === "Right" ? "Right" : "Not this"),
      h("div", { class: "result-text" },
        lesson.scope === "Words" ? h("strong", { class: "result-title" }, what) : externalLink(lesson.url, what, "result-title"),
        h("div", { class: "result-meta" }, [lesson.scope === "Words" ? `from “${lesson.title}”` : lesson.storeName, lesson.stockTaskId ? `only in ${task?.name || lesson.stockTaskId}` : "every watch",
          relative(lesson.at), lesson.undoneAt ? "undone" : null].filter(Boolean).join(" · "))),
      lesson.undoneAt ? button("Use again", { kind: "small", onClick: () => undo(lesson, false) }) : button("Undo", { kind: "small", onClick: () => undo(lesson, true) }));
  }));
}

function learnedList(learned) {
  if (!learned.length) return h("div", { class: "card soft" }, emptyState("grid", "No new set yet.", "When two or more stores sell boxes and bundles of a set nobody told the app about, it learns the name."));
  const reject = async (set, rejected) => {
    try {
      await post("/set/reject", { id: set.id, rejected });
      await loadSets();
      await afterTeaching();
    } catch (error) {
      toast(errorText(error), "error");
    }
  };
  return h("ul", { class: "result-rows card" }, learned.map((set) => h("li", { class: `result-row ${set.rejected ? "undone" : ""}` },
    h("div", { class: "result-text" }, h("strong", { class: "result-title" }, set.name),
      h("div", { class: "result-meta" }, `${GAMES[gameKey(set.game)]} · in ${set.stores} stores · learned ${relative(set.learnedAt)}${set.rejected ? " · you said it isn't a set" : ""}`)),
    set.rejected ? button("It is a set", { kind: "small", onClick: () => reject(set, false) }) : button("Not a set", { kind: "small", onClick: () => reject(set, true) }))));
}

/** A line on top of the pages where the results are, while something waits for an answer. */
function decideNotice() {
  const count = doubts().length;
  return count ? h("a", { class: "callout decide-notice", href: routeHash("decide") }, icon("choice"),
    h("div", {}, h("strong", {}, `${count} ${count === 1 ? "result" : "results"} to decide`), " · the bot isn't sure and won't alert until you say."), icon("chevron")) : null;
}

/* ----- Set picker ----- */

const setName = (id) => (state.sets || []).find((set) => set.id === id)?.name || id;

/** Chips with the sets of a game, newest first; the older ones unfold. selected is a Set of ids that the picker changes. */
function setPicker(game, selected, onChange) {
  const box = h("div", { class: "store-picks", role: "group", "aria-label": "Sets" });
  let all = false;
  const render = () => {
    const sets = (state.sets || []).filter((set) => set.game === game && !set.rejected);
    const shown = all ? sets : sets.filter((set, index) => index < 10 || selected.has(set.id));
    box.replaceChildren(
      h("button", { type: "button", class: `pick-chip ${selected.size ? "" : "on"}`, "aria-pressed": selected.size ? "false" : "true", onclick: () => { selected.clear(); render(); onChange(); } }, "Any set"),
      ...shown.map((set) => {
        const on = selected.has(set.id);
        return h("button", {
          type: "button", class: `pick-chip ${on ? "on" : ""}`, "aria-pressed": on ? "true" : "false",
          onclick: () => { if (on) selected.delete(set.id); else selected.add(set.id); render(); onChange(); },
        }, set.name, set.learned ? h("span", { class: "muted" }, " new") : null);
      }));
    if (sets.length > shown.length) box.append(h("button", { type: "button", class: "text-link small", onclick: () => { all = true; render(); } }, `${sets.length - shown.length} older sets`));
  };
  if (!state.sets) loadSets().then(render);
  render();
  return box;
}
