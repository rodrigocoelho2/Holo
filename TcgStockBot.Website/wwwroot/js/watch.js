"use strict";

/* ==========================================================================
   Watching (the watch list), the watched product page and the "Watch a product" wizard.
   A watched product is a stock task: usually one set (Chaos Rising) or one product (30th ETB), with the words it must /
   must not have, the product kinds wanted, the price rule (MSRP + margin, or a fixed maximum) and the stores.
   ========================================================================== */

/* ----- A vigiar ----- */

RENDERERS.watching = function viewWatchlist() {
  const insights = state.tasks.map(taskInsight);
  const storeCount = new Set(insights.flatMap((insight) => insight.stores.map((store) => store.name))).size;
  const inGame = insights.filter((insight) => inGameTab(insight.task.game));
  const statusOf = (insight) => (insight.status === "stock" ? "stock" : insight.status === "paused" ? "paused" : "searching");
  const counts = { all: inGame.length, stock: 0, searching: 0, paused: 0 };
  for (const insight of inGame) counts[statusOf(insight)]++;

  const grid = h("div", { class: "watch-grid" });
  const renderGrid = () => {
    const visible = inGame.filter((insight) => (state.watchStatus === "all" || statusOf(insight) === state.watchStatus)
      && (!state.watchQuery || matchesWords(state.watchQuery, insight.task.name, insight.task.searchQuery, insight.task.id)));
    const order = { stock: 0, searching: 1, waiting: 1, error: 2, paused: 3 };
    visible.sort((a, b) => (order[a.status] - order[b.status]) || (a.task.name || "").localeCompare(b.task.name || "", "en"));
    grid.replaceChildren(...(visible.length ? visible.map(watchCard)
      : [h("div", { class: "card soft span-all" }, emptyState("eye", state.tasks.length === 0 ? "You are not watching any product yet." : "No products with this filter.",
        state.tasks.length === 0 ? "Search a product in every store, pick the right results and the bot starts watching it." : null,
        state.tasks.length === 0 ? linkButton("Watch a product", routeHash("watch"), { iconName: "plus", kind: "primary" }) : null))]));
  };
  renderGrid();

  return [
    pageHead("Watching", `${state.tasks.length} ${state.tasks.length === 1 ? "product" : "products"} in ${storeCount} ${storeCount === 1 ? "store" : "stores"}. Each card shows the best price of each type (ETB, Bundle, Display…).`, [
      watchMenu(),
      linkButton("Watch a product", routeHash("watch"), { iconName: "plus", kind: "primary" }),
    ]),
    decideNotice(),
    gameTabs(insights.map((insight) => insight.task.game), "products"),
    h("div", { class: "toolbar wrap" },
      segmented([["all", "All", null], ["stock", "With offers", counts.stock], ["searching", "Searching", counts.searching], ["paused", "Paused", counts.paused]],
        state.watchStatus, (value) => { state.watchStatus = value; renderGrid(); }, "Status"),
      h("div", { class: "toolbar-end" }, searchField(state.watchQuery, "Filter", (value) => { state.watchQuery = value; renderGrid(); }, "watch-search", "Filter products"))),
    grid,
  ];
};

/** "More" menu of the watch list: bulk actions and JSON import/export. */
function watchMenu() {
  const tasks = state.tasks;
  const item = (label, iconName, onClick, disabled = false, danger = false) =>
    h("button", { type: "button", class: `menu-item ${danger ? "danger" : ""}`, disabled, onclick: (event) => { event.currentTarget.closest("details").open = false; onClick(); } }, icon(iconName), label);
  return h("details", { class: "menu" },
    h("summary", { class: "btn", "aria-label": "More actions" }, icon("more"), "More"),
    h("div", { class: "menu-list" },
      item("Resume all", "play", () => setTaskEnabled(null, true), tasks.length === 0),
      item("Pause all", "pause", () => setTaskEnabled(null, false), tasks.length === 0),
      item("Switch all to MSRP + 10%", "check", switchAllToMsrp, !tasks.some((task) => task.priceRule !== "Msrp" && gameKey(task.game) === "Pokemon")),
      h("hr"),
      item("Full form (new)", "edit", () => openTaskDrawer(null)),
      item("Export JSON", "download", exportTasks, tasks.length === 0),
      item("Import JSON", "upload", openTaskImportDrawer),
      h("hr"),
      item("Delete all", "trash", deleteAllTasks, tasks.length === 0, true)));
}

/** Moves every Pokémon product still on a fixed maximum to "MSRP + 10%" (the fixed maximum is dropped). */
async function switchAllToMsrp() {
  const targets = state.tasks.filter((task) => task.priceRule !== "Msrp" && gameKey(task.game) === "Pokemon");
  if (!await confirmDialog({
    title: `Switch ${targets.length} ${targets.length === 1 ? "product" : "products"} to MSRP + 10%?`,
    message: "Each type (ETB, Bundle, Display, Booster…) is compared with its own MSRP, plus 10%. The fixed max price no longer counts; types without an MSRP stop alerting. You can change each one in “Edit rules”.",
    confirmLabel: "Switch to MSRP",
  })) return;
  let failed = 0;
  for (const task of targets) {
    try {
      await post("/stocktask/save", { ...taskToJson(task), isNew: false, priceRule: "Msrp", msrpTolerancePercent: 10, maxPrice: 0 });
    } catch {
      failed++;
    }
  }
  await reloadConfiguration();
  toast(failed ? `${targets.length - failed} updated, ${failed} failed` : `${targets.length} products now use MSRP + 10%`, failed ? "error" : "success");
}

const STATUS_TONES = { stock: "accent", searching: "", waiting: "", error: "red", paused: "muted" };

/** One watched product: what it is, its rule, and per product kind the best offer now. */
function watchCard(insight) {
  const { task } = insight;
  const link = routeHash("watched", task.id);
  const kinds = kindBreakdown(insight);
  const shown = kinds.slice(0, 5);
  const offerCount = new Set(insight.matches.map((listing) => listing.url)).size;
  const statusText = insight.status === "stock" ? `${offerCount} ${offerCount === 1 ? "offer" : "offers"}` : STATUS_LABELS[insight.status];

  return h("article", { class: `watch-card ${insight.status}` },
    h("header", { class: "watch-head" },
      h("a", { href: link, tabindex: "-1", "aria-hidden": "true" }, productArt({ imageUrl: insight.photo, game: task.game, title: task.name, query: task.searchQuery, size: "thumb" })),
      h("div", { class: "watch-head-text" },
        h("h3", { class: "watch-card-title" }, h("a", { href: link }, task.name || task.id)),
        h("div", { class: "watch-meta" }, gamePill(task.game), h("span", { class: `status-dot ${insight.status}` }), h("span", { class: STATUS_TONES[insight.status] }, statusText))),
      switchInput(task.enabled, (checked) => setTaskEnabled(task.id, checked), task.enabled ? `Pause ${task.name}` : `Resume ${task.name}`)),
    h("div", { class: "rule-line" }, icon("check", "rule-icon"), h("span", {}, priceRuleText(task, true), " · ", kindsText(task))),
    shown.length
      ? h("ul", { class: "kind-rows" }, shown.map((group) => kindRow(group)))
      : h("p", { class: "kind-empty" }, insight.status === "paused" ? "Paused: not being searched." : insight.reports.length ? "No store has this product right now." : "Waiting for the first check."),
    h("footer", { class: "watch-foot" },
      kinds.length > shown.length ? h("span", { class: "muted small" }, `+${kinds.length - shown.length} types`) : h("span", { class: "muted small" }, `${insight.stores.length} stores · ${insight.lastChecked ? relative(insight.lastChecked) : "not checked yet"}`),
      h("a", { class: "text-link small", href: link }, "See all", icon("chevron"))));
}

/** One product kind of a card: the best price within the rule (or the cheapest above it), and how many stores. */
function kindRow(group) {
  let price = null, tone = "dim", note;
  if (group.best) { price = group.best.price; tone = "accent"; note = group.best.storeName; }
  else if (group.above) {
    price = group.above.price; tone = "amber";
    // Why it doesn't alert: over the limit, the language isn't in the title, or the type has no MSRP.
    const why = { AboveMaxPrice: "above", LanguageUnknown: "language?", NoMsrp: "no MSRP", NoPrice: "no price" }[group.above.outcome] || "not alerting";
    note = `${why} · ${shortStoreName(group.above.storeName)}`;
  }
  else note = group.soldOut ? `sold out at ${group.storeCount} ${group.storeCount === 1 ? "store" : "stores"}` : "no stock";
  return h("li", { class: `kind-row ${group.best ? "ok" : ""}` },
    h("span", { class: "kind-name" }, group.label),
    h("span", { class: "kind-note" }, note),
    h("span", { class: `kind-price mono ${tone}` }, price !== null ? money(price) : "—"));
}

/* ----- Produto ----- */

RENDERERS.watched = function viewProduct() {
  const task = findTask(state.route.param);
  const back = h("a", { class: "back-link", href: routeHash("watching") }, icon("back"), "Watching");
  if (!task) {
    return [back, h("div", { class: "card soft" }, emptyState("eye", "This product is no longer watched.", null, linkButton("See all", routeHash("watching"))))];
  }

  const insight = taskInsight(task);
  const kinds = kindBreakdown(insight);
  const photoListing = [...insight.matches, ...insight.aboveMax, ...insight.tracked].find((listing) => safeHref(listing.imageUrl));
  const offerCount = new Set(insight.matches.map((listing) => listing.url)).size;
  const statusChip = insight.status === "stock"
    ? h("span", { class: "status-chip-lg stock" }, `${offerCount} ${offerCount === 1 ? "offer" : "offers"} at your price`)
    : h("span", { class: `status-chip-lg ${insight.status}` }, STATUS_LABELS[insight.status]);

  const keywordChips = (words, tone) => words.length
    ? h("div", { class: "kw-row" }, words.map((word) => h("span", { class: `kw small ${tone}` }, word)))
    : h("span", { class: "muted" }, "—");

  return [
    back,
    h("section", { class: "product-hero" },
      h("div", { class: "product-photo" },
        productArt({ imageUrl: photoListing?.imageUrl, game: task.game, title: task.name, query: task.searchQuery, size: "square" }),
        photoListing ? h("span", { class: "photo-credit" }, `Image from ${photoListing.storeName}`) : null),
      h("div", { class: "product-info" },
        h("div", { class: "tag-row" }, statusChip, gamePill(task.game), h("span", { class: "tag" }, TASK_LANGUAGES[task.language]?.[1] || "English")),
        h("h1", { class: "product-title" }, task.name || task.id),
        h("p", { class: "rule-sentence" }, "Alerts when it shows up ", h("strong", {}, "in stock"), ", in ", h("strong", {}, TASK_LANGUAGES[task.language]?.[1] || "English"),
          " and ", h("strong", {}, priceRuleText(task).replace("Up to", "up to")), ". Types: ", h("strong", {}, kindsText(task)), task.setIds?.length ? [". Sets: ", h("strong", {}, task.setIds.map(setName).join(", "))] : null, "."),
        task.priceRule === "Msrp" ? limitsTable(task, kinds) : null,
        h("dl", { class: "rules" },
          h("dt", {}, "Search"), h("dd", {}, h("code", { class: "kw mono" }, task.searchQuery)),
          task.requiredKeywords?.length ? [h("dt", {}, "Must have"), h("dd", {}, keywordChips(task.requiredKeywords, "accent"))] : null,
          task.excludedKeywords?.length ? [h("dt", {}, "Ignore if it has"), h("dd", {}, keywordChips(task.excludedKeywords, "red"))] : null),
        h("div", { class: "button-row" },
          button("Check now", { iconName: "bolt", onClick: runNow, kbd: "R" }),
          button("Edit rules", { iconName: "edit", onClick: () => openTaskDrawer(task) }),
          task.enabled
            ? button("Pause", { iconName: "pause", onClick: () => setTaskEnabled(task.id, false) })
            : button("Resume", { iconName: "play", kind: "primary", onClick: () => setTaskEnabled(task.id, true) }),
          button("Duplicate", { iconName: "copy", onClick: () => openTaskDrawer({ ...task, id: "", name: `${task.name} (copy)` }, true) }),
          button("Delete", { kind: "text-danger", onClick: () => deleteTask(task) })))),

    h("div", { class: "split" },
      h("section", { class: "split-main section", "aria-labelledby": "found-h" }, productResults(insight, kinds)),
      h("aside", { class: "split-side" }, productAlertsCard(insight), productStoresCard(insight))),
  ];
};

/** The price limit of each product kind under the MSRP rule (the kinds wanted, or the ones found). */
function limitsTable(task, kinds) {
  const codes = (task.kinds || []).length ? task.kinds : [...new Set([...kinds.map((group) => group.kind), "etb", "booster-bundle", "booster-display", "booster-pack"])];
  const rows = codes.map((code) => ({ code, msrp: msrpOf(code, task.game), limit: limitFor(task, code) }))
    .filter((row) => row.limit !== null).sort((a, b) => kindOrder(a.code) - kindOrder(b.code)).slice(0, 8);
  if (!rows.length) return null;
  return h("div", { class: "limits" }, rows.map((row) => h("div", { class: "limit" },
    h("span", {}, kindLabel(row.code)),
    h("strong", { class: "mono" }, `up to ${money(row.limit)}`),
    row.msrp ? h("small", {}, `MSRP ${money(row.msrp)}`) : h("small", {}, "no MSRP"))));
}

function productResults(insight, kinds) {
  const { task } = insight;
  const only = state.productOnlyCandidates;
  const byKind = state.productGroup !== "store";
  const total = insight.reports.reduce((sum, report) => sum + report.listings.length, 0);
  const candidateCount = insight.reports.reduce((sum, report) => sum + report.listings.filter((listing) => !isHidden(listing)).length, 0);
  const keep = (listing) => isHidden(listing) !== only;
  const failed = insight.reports.filter((report) => !report.succeeded);
  const waiting = insight.stores.filter((store) => !insight.reports.some((report) => report.storeName === store.name)).map((store) => store.name);
  const last = insight.lastChecked;

  let body;
  if (!only) body = hiddenBlocks(task, insight);
  else if (byKind) {
    const groups = new Map();
    for (const report of insight.reports.filter((item) => item.succeeded)) {
      for (const listing of report.listings.filter(keep)) {
        const kind = listing.kind || "other";
        if (!groups.has(kind)) groups.set(kind, []);
        groups.get(kind).push({ ...listing, storeName: report.storeName, checkedAt: report.checkedAt });
      }
    }
    const ordered = [...groups.entries()].map(([kind, listings]) => ({ kind, listings, info: kinds.find((group) => group.kind === kind) }))
      .sort((a, b) => (b.listings.some((listing) => isMatch(listing.outcome)) - a.listings.some((listing) => isMatch(listing.outcome))) || kindOrder(a.kind) - kindOrder(b.kind));
    body = ordered.length
      ? h("div", { class: "store-blocks" }, ordered.map((group) => kindBlock(task, group, insight)))
      : null;
  } else {
    const withResults = insight.reports.filter((report) => report.succeeded && report.listings.some(keep))
      .sort((a, b) => (b.listings.some((listing) => isMatch(listing.outcome)) - a.listings.some((listing) => isMatch(listing.outcome))) || a.storeName.localeCompare(b.storeName, "en"));
    body = withResults.length ? h("div", { class: "store-blocks" }, withResults.map((report) => storeBlock(task, report, keep, insight))) : null;
  }
  const empty = insight.reports.filter((report) => report.succeeded && !report.listings.some(keep)).map((report) => report.storeName);

  return [
    h("div", { class: "section-head" },
      h("div", {},
        h("h2", { id: "found-h" }, "What the stores have"),
        h("p", { class: "section-sub" }, last ? `Last search ${relative(last)}. Each result says why it alerted or not.` : "This product hasn't been searched yet.")),
      total ? h("div", { class: "button-row" },
        only ? segmented([["kind", "By type"], ["store", "By store"]], byKind ? "kind" : "store",
          (value) => { state.productGroup = value; writePreference("productGroup", value); renderView(true); }, "Group") : null,
        segmented([["candidates", "Shown", candidateCount], ["all", "Hidden", total - candidateCount]], only ? "candidates" : "all",
          (value) => { state.productOnlyCandidates = value === "candidates"; writePreference("onlyProducts", state.productOnlyCandidates); renderView(true); }, "Results")) : null),
    body || h("div", { class: "card soft" }, emptyState("search", insight.reports.length ? "No store found this product." : "Waiting for the first check.",
      insight.reports.length ? "Try another search text in “Edit rules”." : "Press “Check now” to skip waiting for the next cycle.")),
    failed.length ? h("div", { class: "callout red" }, icon("alert"), h("div", {},
      h("strong", {}, `${failed.length} ${failed.length === 1 ? "store" : "stores"} failed: `),
      failed.map((report, index) => [index ? " · " : "", h("span", { title: report.error || "" }, report.storeName)]))) : null,
    only && empty.length ? h("p", { class: "muted small" }, `No results at: ${empty.join(", ")}.`) : null,
    waiting.length ? h("p", { class: "muted small" }, `Waiting for the first search: ${waiting.join(", ")}.`) : null,
  ];
}

/** What the stores also returned and this product leaves out, grouped by why. */
function hiddenBlocks(task, insight) {
  const groups = new Map();
  for (const report of insight.reports.filter((item) => item.succeeded)) {
    for (const listing of report.listings.filter(isHidden)) {
      const code = listing.reasons?.[0]?.code || "MissingWord";
      if (!groups.has(code)) groups.set(code, []);
      groups.get(code).push({ ...listing, storeName: report.storeName });
    }
  }
  const order = Object.keys(HIDDEN_GROUPS);
  const blocks = [...groups.entries()].sort(([a], [b]) => order.indexOf(b) - order.indexOf(a));
  return blocks.length ? h("div", { class: "store-blocks" }, blocks.map(([code, listings]) => h("details", { class: "store-block hidden-block" },
    h("summary", { class: "store-block-head" }, h("strong", {}, HIDDEN_GROUPS[code] || code), h("span", { class: "store-block-meta" }, `${listings.length} ${listings.length === 1 ? "result" : "results"}`)),
    h("ul", { class: "result-rows" }, listings.sort((a, b) => a.title.localeCompare(b.title, "en")).slice(0, 80).map((listing) => resultRow(task, listing, insight, true))))))
    : h("div", { class: "card soft" }, emptyState("check", "Nothing hidden."));
}

/** Results of one product kind, across stores, cheapest offer first. */
function kindBlock(task, group, insight) {
  const listings = group.listings.slice()
    .sort((a, b) => (isMatch(b.outcome) - isMatch(a.outcome)) || ((b.inStock) - (a.inStock)) || byPrice(a, b)).slice(0, 15);
  const hasMatch = group.listings.some((listing) => isMatch(listing.outcome));
  const msrp = group.info?.msrp ?? group.listings.find((listing) => listing.msrp)?.msrp ?? null;
  const limit = group.info?.limit ?? null;
  return h("article", { class: `store-block ${hasMatch ? "match" : ""}` },
    h("header", { class: "store-block-head" },
      h("strong", {}, kindLabel(group.kind)),
      hasMatch ? h("span", { class: "tag accent small" }, "at your price") : null,
      h("span", { class: "store-block-meta" },
        msrp ? `MSRP ${money(msrp)}` : "no MSRP",
        limit ? ` · alerts up to ${money(limit)}` : "",
        ` · ${group.listings.length} ${group.listings.length === 1 ? "result" : "results"}`)),
    h("ul", { class: "result-rows" }, listings.map((listing) => resultRow(task, listing, insight, true))));
}

/** Results of one store (the "By store" view). */
function storeBlock(task, report, keep, insight) {
  const store = findStore(report.storeName);
  const listings = report.listings.filter(keep).slice()
    .sort((a, b) => (isMatch(b.outcome) - isMatch(a.outcome)) || ((b.outcome === "AboveMaxPrice") - (a.outcome === "AboveMaxPrice")) || byPrice(a, b))
    .slice(0, 12);
  const kind = report.listings.some((listing) => isMatch(listing.outcome)) ? "match"
    : report.listings.some((listing) => listing.outcome === "AboveMaxPrice" && listing.inStock) ? "above" : "none";

  return h("article", { class: `store-block ${kind}` },
    h("header", { class: "store-block-head" },
      h("span", { class: `sq ${kind === "match" ? "ok" : kind === "above" ? "slow" : "off"}`, "aria-hidden": "true" }),
      h("strong", {}, report.storeName),
      store ? h("span", { class: "tag small" }, PLATFORM_LABELS[store.platform] || store.platform) : null,
      h("span", { class: "store-block-meta mono" }, `${relative(report.checkedAt)} · ${durationText(report.durationMs)}`)),
    h("ul", { class: "result-rows" }, listings.map((listing) => resultRow(task, { ...listing, storeName: report.storeName }, insight, false))));
}

function resultRow(task, listing, insight, showStore) {
  const meta = [];
  if (showStore) meta.push(listing.storeName);
  else meta.push(listing.kindLabel || kindLabel(listing.kind));
  meta.push(listing.inStock ? "in stock" : "sold out", LANGUAGES[listing.language] || listing.language);
  if (listing.seller) meta.push(`sold by ${listing.seller}`);
  const showLowest = listing.lowestPrice !== null && listing.lowestPrice !== undefined && listing.price !== null && listing.lowestPrice < listing.price - 0.005;

  return h("li", { class: `result-row ${isMatch(listing.outcome) ? "match" : ""}` },
    productArt({ imageUrl: listing.imageUrl, game: task.game, title: listing.title, query: task.searchQuery, size: "thumb" }),
    h("div", { class: "result-text" },
      externalLink(listing.url, listing.title, "result-title"),
      h("div", { class: "result-meta" }, meta.join(" · "), listing.preOrder ? h("span", { class: "tag accent small" }, "Pre-order") : null),
      whyBox(listing, task)),
    h("div", { class: "result-price" },
      h("span", { class: `mono price ${isMatch(listing.outcome) ? "accent" : listing.outcome === "AboveMaxPrice" ? "amber" : ""}` }, money(listing.price)),
      listing.priceHistoryKey && TRACKED_OUTCOMES.has(listing.outcome)
        ? iconButton("chart", `Price history of ${listing.title}`, () => openPriceHistory(listing.priceHistoryKey), "tiny")
        : null,
      h("span", { class: "lowest" }, msrpPill(listing.price, listing.msrp), showLowest ? ` low ${money(listing.lowestPrice)}` : null)),
    verdict(task, listing, insight));
}

/** Why a result alerted or not, in a few words; the whole story is in its "Why" box. */
function verdict(task, listing, insight) {
  switch (listing.outcome) {
    case "Match": {
      const alerted = insight.alerts.some((alert) => alert.url === listing.url);
      return h("span", { class: "verdict accent solid" }, alerted ? "Alerted · at your price" : "At your price");
    }
    case "MatchLanguageToConfirm":
      return h("span", { class: "verdict amber" }, "At your price · check the language");
    case "AboveMaxPrice": {
      const limit = listing.priceLimit ?? task.maxPrice;
      return h("span", { class: "verdict amber" }, listing.price && limit ? `Above · alerts up to ${money(limit)}` : "Above your price");
    }
    default: {
      if (isHidden(listing) && listing.reasons?.length) return h("span", { class: "verdict" }, reasonText(listing.reasons[0]));
      const [label, tone] = OUTCOMES[listing.outcome] || [listing.outcome, "plain"];
      return h("span", { class: `verdict ${tone === "plain" ? "" : tone}` }, label);
    }
  }
}

function productAlertsCard(insight) {
  const alerts = insight.alerts.slice(0, 6);
  return h("section", { class: "card side-card", "aria-labelledby": "product-alerts-h" },
    h("div", { class: "side-card-head" }, h("h2", { id: "product-alerts-h" }, "Alerts for this product"),
      insight.alerts.length > 6 ? h("a", { class: "text-link small", href: routeHash("alerts") }, "See all") : null),
    alerts.length === 0
      ? h("p", { class: "muted small" }, "No alerts yet. When a store has it at your price, you'll be told.")
      : h("ol", { class: "timeline" }, alerts.map((alert) => h("li", {},
        h("time", { class: "mono", datetime: alert.at }, `${dayHeading(alert.at)}, ${clock(alert.at)}`),
        h("div", { class: "timeline-main" }, h("strong", {}, alert.storeName), ` · ${money(alert.price)}`),
        h("div", { class: "timeline-sub muted", title: alert.title }, alert.title),
        alert.languageToConfirm ? h("div", { class: "timeline-sub amber" }, "Language to check") : null,
        safeHref(alert.url) ? h("a", { class: "text-link small", href: alert.url, target: "_blank", rel: "noopener noreferrer" }, "Open", icon("external")) : null))));
}

function productStoresCard(insight) {
  const names = insight.task.storeNames || [];
  return h("section", { class: "card side-card", "aria-labelledby": "product-stores-h" },
    h("div", { class: "side-card-head" }, h("h2", { id: "product-stores-h" }, "Stores watched")),
    insight.stores.length
      ? h("div", { class: "kw-row" }, insight.stores.map((store) => h("span", { class: "kw small" }, store.name)))
      : h("p", { class: "muted small" }, "No active store for this product."),
    h("p", { class: "muted small" }, names.length ? "Only the stores picked in the rules." : "Every active store (none picked in the rules)."));
}

/* ----- Price history of one listing ----- */

async function openPriceHistory(key) {
  let history;
  try {
    history = await api(`/pricehistory/get?identifier=${encodeURIComponent(key)}`);
  } catch (error) {
    toast(errorText(error), "error");
    return;
  }

  const summary = history.summary;
  const points = [...history.points].reverse();
  const stat = (label, value, note) => h("div", { class: "stat-box small" }, h("span", {}, label), h("strong", { class: "mono" }, value), note ? h("small", {}, note) : null);

  openDrawer({
    title: summary.title,
    subtitle: `${summary.storeName} · known since ${dateTime(summary.firstSeen)}`,
    body: [
      h("div", { class: "stat-boxes four" },
        stat("Now", money(summary.currentPrice), summary.currentInStock ? "in stock" : "sold out"),
        stat("Low", money(summary.lowestPrice), dateTime(summary.lowestPriceAt)),
        stat("High", money(summary.highestPrice)),
        stat("Changes", String(summary.pointCount))),
      drawerSection("Price over time", priceHistoryChart(history)),
      drawerSection("Changes",
        h("div", { class: "table-wrap" }, h("table", {},
          h("thead", {}, h("tr", {}, h("th", {}, "Since"), h("th", { class: "num" }, "Price"), h("th", {}, "Stock"))),
          h("tbody", {}, points.map((point) => h("tr", {},
            h("td", { class: "nowrap" }, dateTime(point.at)),
            h("td", { class: "num mono" }, money(point.price)),
            h("td", {}, point.inStock ? pill("In stock", "accent") : pill("Sold out")))))))),
    ],
    footer: [
      button("Close", { kind: "ghost", onClick: closeDrawer }),
      safeHref(summary.url) ? linkButton("Open product", summary.url, { kind: "primary", external: true, trailingIcon: "external" }) : null,
    ],
  });
}

/** Round step for price ticks (1, 2, 5 × 10^n) so the axis shows 3–5 clean values. */
function niceStep(range) {
  const rough = range / 4;
  const power = 10 ** Math.floor(Math.log10(rough || 1));
  return [1, 2, 5, 10].map((factor) => factor * power).find((step) => step >= rough) || power;
}

/**
 * Step chart of one product's price: the price holds until the next change. In-stock stretches are a solid
 * accent line, sold-out stretches a dashed muted line (and "esgotado" in the tooltip and the table), so stock
 * is never told by colour alone.
 */
function priceHistoryChart(history) {
  const points = history.points.map((point) => ({ ...point, time: new Date(point.at).getTime() }));
  if (points.length === 0) return emptyState("chart", "No points.");

  const width = 516, height = 220, left = 56, right = 64, top = 14, bottom = 28;
  const lastSeen = Math.max(new Date(history.summary.lastSeen).getTime(), points[points.length - 1].time);
  const start = points[0].time;
  const end = lastSeen > start ? lastSeen : start + 3600e3;

  const prices = points.map((point) => point.price);
  const low = Math.min(...prices), high = Math.max(...prices);
  const step = niceStep(Math.max(high - low, high * 0.1, 1));
  const yMin = Math.max(0, Math.floor((low - step * 0.5) / step) * step);
  const yMax = Math.ceil((high + step * 0.5) / step) * step;

  const x = (time) => left + ((time - start) / (end - start)) * (width - left - right);
  const y = (price) => top + (1 - (price - yMin) / (yMax - yMin)) * (height - top - bottom);

  const grid = [];
  for (let value = yMin; value <= yMax + 1e-9; value += step) {
    grid.push(svg("line", { class: "history-grid", x1: left, x2: width - right, y1: y(value), y2: y(value) }),
      svg("text", { class: "history-axis", x: left - 8, y: y(value) + 4, "text-anchor": "end" }, money(value).replace(",00", "")));
  }

  const segments = points.map((point, index) => {
    const until = index + 1 < points.length ? points[index + 1].time : end;
    const next = points[index + 1];
    const path = `M${x(point.time)},${y(point.price)} H${x(until)}` + (next ? ` V${y(next.price)}` : "");
    return svg("path", { class: point.inStock ? "history-line" : "history-line sold-out", d: path });
  });

  const lowest = points.reduce((bestPoint, point) => (point.price < bestPoint.price ? point : bestPoint), points[0]);
  const current = points[points.length - 1];
  const markers = points.map((point) => svg("circle", { class: point.inStock ? "history-dot" : "history-dot sold-out", cx: x(point.time), cy: y(point.price), r: 4 }));
  const labels = [svg("text", { class: "history-label", x: x(end) + 8, y: y(current.price) + 4 }, money(current.price))];
  if (lowest !== current && Math.abs(y(lowest.price) - y(current.price)) > 14) {
    labels.push(svg("text", { class: "history-label", x: x(lowest.time), y: y(lowest.price) + 18, "text-anchor": "middle" }, `low ${money(lowest.price)}`));
  }

  const axis = [
    svg("line", { class: "history-grid", x1: left, x2: width - right, y1: height - bottom, y2: height - bottom }),
    svg("text", { class: "history-axis", x: left, y: height - 8, "text-anchor": "start" }, dayMonthFormat.format(new Date(start))),
    svg("text", { class: "history-axis", x: width - right, y: height - 8, "text-anchor": "end" }, dayMonthFormat.format(new Date(end))),
  ];

  const crosshair = svg("line", { class: "history-crosshair", x1: 0, x2: 0, y1: top, y2: height - bottom, visibility: "hidden" });
  const focusDot = svg("circle", { class: "history-dot focus", r: 5, visibility: "hidden" });
  const tooltip = h("div", { class: "history-tooltip", role: "status" });
  tooltip.hidden = true;

  let focusedIndex = points.length - 1;
  const show = (index, pointerX) => {
    const point = points[index];
    const px = pointerX ?? x(point.time);
    crosshair.setAttribute("x1", px); crosshair.setAttribute("x2", px); crosshair.setAttribute("visibility", "visible");
    focusDot.setAttribute("cx", px); focusDot.setAttribute("cy", y(point.price)); focusDot.setAttribute("visibility", "visible");
    tooltip.replaceChildren(h("strong", {}, money(point.price)), h("span", {}, point.inStock ? "in stock" : "sold out"), h("span", { class: "muted" }, `since ${dateTime(point.at)}`));
    tooltip.hidden = false;
    tooltip.style.left = `${Math.min(Math.max((px / width) * 100, 12), 78)}%`;
  };
  const hide = () => { crosshair.setAttribute("visibility", "hidden"); focusDot.setAttribute("visibility", "hidden"); tooltip.hidden = true; };
  const indexAt = (time) => { let found = 0; points.forEach((point, index) => { if (point.time <= time) found = index; }); return found; };

  const plot = svg("svg", {
    class: "history-chart", viewBox: `0 0 ${width} ${height}`, role: "img", tabindex: 0,
    "aria-label": `Price of ${history.summary.title}: now ${money(current.price)}, low ${money(lowest.price)}, high ${money(high)}. The table below has every value.`,
  }, grid, axis, segments, markers, labels, crosshair, focusDot,
  svg("rect", { class: "history-hit", x: left, y: top, width: width - left - right, height: height - top - bottom }));

  plot.addEventListener("pointermove", (event) => {
    const box = plot.getBoundingClientRect();
    const px = ((event.clientX - box.left) / box.width) * width;
    const clamped = Math.min(Math.max(px, left), width - right);
    const time = start + ((clamped - left) / (width - left - right)) * (end - start);
    focusedIndex = indexAt(time);
    show(focusedIndex, clamped);
  });
  plot.addEventListener("pointerleave", hide);
  plot.addEventListener("focus", () => show(focusedIndex));
  plot.addEventListener("blur", hide);
  plot.addEventListener("keydown", (event) => {
    if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
    event.preventDefault();
    focusedIndex = Math.min(Math.max(focusedIndex + (event.key === "ArrowRight" ? 1 : -1), 0), points.length - 1);
    show(focusedIndex);
  });

  return h("div", {},
    h("div", { class: "history-box" }, plot, tooltip),
    h("div", { class: "history-key" },
      h("span", {}, svg("svg", { viewBox: "0 0 24 8", class: "key-line" }, svg("path", { class: "history-line", d: "M1,4 H23" })), "in stock"),
      h("span", {}, svg("svg", { viewBox: "0 0 24 8", class: "key-line" }, svg("path", { class: "history-line sold-out", d: "M1,4 H23" })), "sold out")));
}

/* ----- Vigiar produto (wizard) ----- */

const WIZARD_WORKERS = 4;

const wordsOf = (text) => normalizeText(text).replace(/[^a-z0-9]+/g, " ").split(" ").filter(Boolean);
const titleCase = (text) => text.trim().split(/\s+/).map((word) => (/\d/.test(word) || word.length < 3 ? word : word[0].toUpperCase() + word.slice(1))).join(" ");

/** The types each game sells, the usual ones first. */
const GAME_KINDS = {
  Pokemon: ["etb", "booster-bundle", "booster-display", "half-display", "ultra-premium", "super-premium", "premium-collection", "collection", "binder-collection", "poster-collection",
    "ex-box", "tin", "mini-tin", "checklane-blister", "blister-3", "blister-2", "build-battle", "booster-pack"],
  Magic: ["booster-display", "collector-booster-display", "bundle", "gift-bundle", "commander-deck", "draft-booster-display", "collector-booster", "booster-pack"],
  OnePiece: ["booster-display", "deck", "booster-pack", "collection"],
  Riftbound: ["booster-display", "deck", "booster-pack"],
  Cyberpunk: ["booster-display", "deck", "booster-pack"],
  Lorcana: ["booster-display", "deck", "collection", "booster-pack"],
};

/** How stores write each type: what goes in their search box. */
const KIND_QUERIES = {
  etb: "elite trainer box", "booster-bundle": "booster bundle", "booster-display": "booster box", "half-display": "booster box", "collector-booster-display": "collector booster box",
  "ultra-premium": "premium collection", "super-premium": "premium collection", "premium-collection": "premium collection", "commander-deck": "commander deck", bundle: "bundle", "gift-bundle": "gift bundle",
  "checklane-blister": "blister", "blister-3": "blister", "blister-2": "blister", "mini-tin": "mini tin", "ex-box": "ex box", "booster-pack": "booster",
};

function newWizard() {
  return {
    text: "", game: "Pokemon", setIds: new Set(), kinds: new Set(), language: "English",
    query: "", queryTouched: false,
    running: false, searched: false, done: 0, total: 0,
    results: [],                                          // ListingReportDTO + storeName
    failures: [],                                         // { storeName, message }
    rules: { name: "", required: [], excluded: [], maxPrice: "", stores: new Set(), priceRule: "Msrp", tolerance: 10 },
    touched: new Set(),                                   // rule fields the user edited: suggestions leave them alone
    saving: false,
    errors: null,
  };
}

RENDERERS.watch = function viewNewWatch() {
  if (!state.wizard) state.wizard = newWizard();
  const wizard = state.wizard;
  const root = h("div", { class: "wizard" });

  const render = () => keepFocus(root, () => {
    const step = wizard.searched ? 2 : 1;
    root.replaceChildren(
      h("a", { class: "back-link", href: routeHash("watching") }, icon("back"), "Cancel"),
      h("header", { class: "page-head" }, h("div", { class: "page-title" }, h("h1", {}, "Watch a product"),
        h("ol", { class: "steps" }, [["Say what it is", 1], ["Check the results and the price", 2]].map(([label, number]) =>
          h("li", { class: number < step ? "done" : number === step ? "on" : "" },
            h("span", { class: "step-num" }, number < step ? icon("check") : number), label))))),
      h("div", { class: "wizard-layout" },
        h("section", { class: "wizard-main", "aria-label": "Results" }, wizardSearch(wizard, render), wizardResults(wizard, render)),
        h("aside", { class: "wizard-side" }, wizardRules(wizard, render))));
  });
  wizard.render = render;                                 // the page can be drawn again while the stores answer
  render();
  return root;
};

/** What is typed in each store's search: the set when there is one, and the type when there is one. */
function wizardQuery(wizard) {
  if (wizard.queryTouched && wizard.query.trim()) return wizard.query.trim();
  const kinds = [...new Set([...wizard.kinds].map((kind) => (kind === "deck" ? (wizard.game === "OnePiece" ? "starter deck" : wizard.game === "Riftbound" ? "champion deck" : "deck") : KIND_QUERIES[kind] || kindLabel(kind).toLowerCase())))];
  const set = wizard.setIds.size === 1 ? setName([...wizard.setIds][0]) : "";
  const kind = kinds.length === 1 ? kinds[0] : "";
  if (set) return `${set} ${kind}`.trim();
  // Only Pokémon has these: some stores leave "pokemon" out of the title.
  if (kind && wizard.game === "Pokemon" && ["elite trainer box", "booster bundle"].includes(kind)) return kind;
  return `${GAMES[wizard.game] === "Pokémon" ? "pokemon" : (GAMES[wizard.game] || "").toLowerCase()} ${kind}`.trim();
}

/** Reads the free text and fills in game, set, type and language. */
async function readWizardText(wizard) {
  const text = wizard.text.trim();
  if (!text || text === wizard.readText) return;
  wizard.readText = text;
  try {
    const read = await post("/finder/read", { text });
    if (read.game && GAMES[read.game]) {
      if (read.game !== wizard.game) { wizard.setIds.clear(); wizard.kinds.clear(); }
      wizard.game = read.game;
    }
    if (read.setId) { wizard.setIds.clear(); wizard.setIds.add(read.setId); }
    if (read.kind) { wizard.kinds.clear(); wizard.kinds.add(read.kind); }
    wizard.language = read.language;
    wizard.understood = Boolean(read.game || read.setId || read.kind);
  } catch {
    wizard.understood = false;
  }
}

function wizardSearch(wizard, render) {
  const changed = () => { if (!wizard.queryTouched) queryInput.value = wizardQuery(wizard); };
  const input = h("input", {
    type: "search", value: wizard.text, placeholder: "e.g. pitch black etb", "aria-label": "What are you looking for", "data-keep-focus": "wizard-text",
    oninput: (event) => {
      wizard.text = event.target.value;
      clearTimeout(wizard.reading);                       // the chips follow the text once the typing stops
      wizard.reading = setTimeout(async () => { await readWizardText(wizard); if (state.wizard === wizard && !wizard.running) wizard.render(); }, 450);
    },
    onkeydown: async (event) => { if (event.key === "Enter") { await readWizardText(wizard); render(); runWizardSearch(wizard, render); } },
  });
  setTimeout(() => { if (!wizard.searched && document.activeElement === document.body) input.focus(); }, 0);

  const kindChips = h("div", { class: "store-picks", role: "group", "aria-label": "Types" }, (GAME_KINDS[wizard.game] || state.msrp.kinds.map((kind) => kind.code).filter((kind) => kind !== "other")).map((kind) => {
    const on = wizard.kinds.has(kind);
    return h("button", {
      type: "button", class: `pick-chip ${on ? "on" : ""}`, "aria-pressed": on ? "true" : "false",
      onclick: () => { if (on) wizard.kinds.delete(kind); else wizard.kinds.add(kind); render(); },
    }, kindLabel(kind));
  }));
  const queryInput = h("input", {
    type: "text", value: wizardQuery(wizard), "data-keep-focus": "wizard-query", "aria-label": "Text sent to the stores",
    oninput: (event) => { wizard.query = event.target.value; wizard.queryTouched = event.target.value.trim() !== ""; },
  });

  return h("div", { class: "wizard-search card" },
    h("div", { class: "wizard-search-row" }, h("label", { class: "search-field big" }, icon("search"), input),
      button(wizard.running ? "Searching…" : "Search stores", { kind: "primary", disabled: wizard.running, onClick: async () => { await readWizardText(wizard); render(); runWizardSearch(wizard, render); } })),
    wizard.readText && wizard.understood === false ? h("p", { class: "amber small" }, "I couldn't tell the game, set or type from that. Pick them below.") : null,
    field("Game", segmented(Object.entries(GAMES).filter(([value]) => value !== "Other").map(([value, label]) => [value, label]), wizard.game,
      (value) => { wizard.game = value; wizard.setIds.clear(); wizard.kinds.clear(); render(); }, "Game")),
    field("Set", setPicker(wizard.game, wizard.setIds, () => { changed(); suggestRules(wizard); })),
    field("Type", kindChips, wizard.kinds.size ? null : "None ticked = every sealed product."),
    field("Language", segmented([["English", "English"], ["Japanese", "Japanese"]], wizard.language, (value) => { wizard.language = value; }, "Language")),
    h("details", { class: "why", open: wizard.queryTouched }, h("summary", {}, "Text sent to the stores"),
      queryInput, h("p", { class: "muted small" }, "Only finds pages. What counts is the game, set, type and language above.")));
}

async function runWizardSearch(wizard, render) {
  if (wizard.running) return;
  const stores = enabledStores().filter((store) => store.platform !== "Manual");
  if (stores.length === 0) { toast("There are no active stores to search.", "error"); return; }

  const query = wizardQuery(wizard);
  Object.assign(wizard, { running: true, searched: true, done: 0, total: stores.length, results: [], failures: [], errors: null });
  suggestRules(wizard);
  render();

  const request = { query, game: wizard.game, setIds: [...wizard.setIds], kinds: [...wizard.kinds], language: wizard.language };
  const queue = [...stores];
  await Promise.all(Array.from({ length: WIZARD_WORKERS }, async () => {
    while (queue.length && state.wizard === wizard) {
      const store = queue.shift();
      try {
        const listings = await post("/finder/search", { ...request, storeName: store.name });
        wizard.results.push(...listings.map((listing) => ({ ...listing, storeName: store.name })));
      } catch (error) {
        wizard.failures.push({ storeName: store.name, message: errorText(error) });
      }
      wizard.done++;
      if (state.wizard === wizard) { suggestRules(wizard); wizard.render(); }
    }
  }));
  wizard.running = false;
  if (state.wizard === wizard) { suggestRules(wizard); wizard.render(); }
}

const wizardShown = (wizard) => wizard.results.filter((listing) => !isHidden(listing) && !isDoubt(listing));

/** Fills the name and the price from what was asked and found, leaving alone whatever the user already edited. */
function suggestRules(wizard) {
  const rules = wizard.rules;
  const shown = wizardShown(wizard);
  if (!wizard.touched.has("name")) {
    const sets = [...wizard.setIds].map(setName);
    const kinds = [...wizard.kinds].map(kindLabel);
    rules.name = [sets.length ? sets.join(" / ") : GAMES[wizard.game], kinds.length > 2 ? `${kinds.length} types` : kinds.join(" / ")].filter(Boolean).join(" ")
      + (wizard.language === "Japanese" ? " (JP)" : "");
  }
  if (!wizard.touched.has("priceRule")) rules.priceRule = wizard.game === "Pokemon" && (!shown.length || shown.some((listing) => listing.msrp)) ? "Msrp" : "MaxPrice";
  if (!wizard.touched.has("maxPrice")) {
    const prices = shown.map((listing) => listing.price).filter((price) => price !== null && price !== undefined).sort((a, b) => a - b);
    // With the MSRP rule the fixed maximum is only an optional fallback: empty unless the user types one.
    rules.maxPrice = rules.priceRule === "MaxPrice" && prices.length ? Math.ceil(prices[Math.floor((prices.length - 1) / 2)]) : "";
  }
}

function wizardResults(wizard, render) {
  if (!wizard.searched) {
    return h("div", { class: "card soft" }, emptyState("search", "Say what it is, not how stores write it.",
      "Spanish names, codes and abbreviations of the same set are recognised, and accessories, single cards and other games stay out."));
  }
  const shown = wizardShown(wizard).sort((a, b) => (b.inStock - a.inStock) || byPrice(a, b));
  const doubtful = wizard.results.filter(isDoubt).sort(byPrice);
  const hidden = wizard.results.filter(isHidden);
  const stores = new Set(shown.map((listing) => listing.storeName));
  const wish = { id: null, name: wizard.rules.name, game: wizard.game, searchQuery: wizardQuery(wizard) };

  /** An answer here is for every watch; the results are read again from the stores' last reply. */
  const answered = async (listing, answer) => {
    if (await teach(lessonRequest(listing, { answer }), answer === "Right" ? "Got it: it shows from now on" : "Hidden")) {
      listing.outcome = answer === "Right" ? (listing.inStock ? "Match" : "OutOfStock") : "NotThis";
      listing.reasons = [{ code: answer === "Right" ? "Approved" : "Taught", detail: "" }];
      suggestRules(wizard);
      wizard.render();
    }
  };
  const card = (listing) => h("div", { class: "pick-card" },
    h("div", { class: "pick-art" }, productArt({ imageUrl: listing.imageUrl, game: wizard.game, title: listing.title, query: wish.searchQuery, size: "card" })),
    h("div", { class: "pick-store" }, listing.storeName, h("span", { class: "muted" }, ` · ${listing.kindLabel || kindLabel(listing.kind)}`)),
    externalLink(listing.url, listing.title, "pick-title"),
    h("details", { class: "why" }, h("summary", {}, isDoubt(listing) ? "Why it's in doubt" : "Why it shows"),
      h("ul", {}, (listing.reasons || []).map((reason) => h("li", {}, reasonText(reason))))),
    h("div", { class: "pick-foot" },
      h("span", { class: "mono price" }, money(listing.price), " ", msrpPill(listing.price, listing.msrp)),
      h("span", { class: listing.inStock ? "accent small" : "muted small" }, listing.inStock ? "In stock" : "Sold out")),
    h("div", { class: "why-actions" },
      isDoubt(listing) ? button("Yes, it is", { iconName: "check", kind: "small", onClick: () => answered(listing, "Right") }) : null,
      button("Not this", { iconName: "close", kind: "small", onClick: () => answered(listing, "NotThis") })));

  return h("div", { class: "wizard-results" },
    h("div", { class: "section-head" },
      h("h2", {}, wizard.running ? `Searching… ${wizard.done} of ${wizard.total} stores` : `${shown.length} ${shown.length === 1 ? "offer" : "offers"} in ${stores.size} ${stores.size === 1 ? "store" : "stores"}`)),
    wizard.running ? h("div", { class: "bar wide" }, h("span", { style: `width:${Math.round((wizard.done / Math.max(1, wizard.total)) * 100)}%` })) : null,
    shown.length ? h("div", { class: "pick-grid" }, shown.map(card))
      : wizard.running ? null : h("div", { class: "card soft" }, emptyState("search", "No store has it right now.", "You can still watch it: you'll be told when one does.")),
    doubtful.length ? [h("div", { class: "section-head" }, h("h2", {}, "You decide"), h("span", { class: "section-note" }, "Something is odd about these.")), h("div", { class: "pick-grid" }, doubtful.map(card))] : null,
    hidden.length ? h("details", { class: "store-block hidden-block" },
      h("summary", { class: "store-block-head" }, h("strong", {}, "Hidden"), h("span", { class: "store-block-meta" }, `${hidden.length} ${hidden.length === 1 ? "result" : "results"}`)),
      h("ul", { class: "result-rows" }, hidden.slice(0, 120).map((listing) => h("li", { class: "result-row" },
        h("div", { class: "result-text" }, externalLink(listing.url, listing.title, "result-title"), h("div", { class: "result-meta" }, listing.storeName)),
        h("span", { class: "verdict" }, listing.reasons?.length ? reasonText(listing.reasons[0]) : ""))))) : null,
    !wizard.running && wizard.failures.length ? h("p", { class: "muted small" }, `No answer: ${wizard.failures.map((failure) => failure.storeName).join(", ")}.`) : null);
}

/** Editable list of words: removable chips and a "+ word" input. */
function keywordEditor(words, tone, onChange, label) {
  const container = h("div", { class: "kw-row editable", role: "group", "aria-label": label });
  const render = () => {
    const input = h("input", {
      type: "text", class: "kw-input", placeholder: "+ word", "aria-label": `Add to “${label}”`, "data-keep-focus": `kw-${slugify(label)}`,
      onkeydown: (event) => {
        if ((event.key === "Enter" || event.key === ",") && input.value.trim()) {
          event.preventDefault();
          words.push(...splitList(input.value).filter((word) => !words.includes(word)));
          onChange(words);
          render();
          container.querySelector(".kw-input")?.focus();
        } else if (event.key === "Backspace" && !input.value && words.length) {
          words.pop();
          onChange(words);
          render();
          container.querySelector(".kw-input")?.focus();
        }
      },
      onblur: () => { if (input.value.trim()) { words.push(...splitList(input.value).filter((word) => !words.includes(word))); onChange(words); render(); } },
    });
    container.replaceChildren(...words.map((word, index) => h("span", { class: `kw ${tone}` }, word,
      h("button", { type: "button", class: "kw-remove", "aria-label": `Remove “${word}”`, onclick: () => { words.splice(index, 1); onChange(words); render(); } }, "×"))), input);
  };
  render();
  return container;
}

function wizardRules(wizard, render) {
  const rules = wizard.rules;
  const disabled = !wizard.searched;
  const chosen = wizardShown(wizard);
  const prices = chosen.map((item) => item.price).filter((price) => price !== null && price !== undefined);
  const low = prices.length ? Math.min(...prices) : null;
  const high = prices.length ? Math.max(...prices) : null;
  const touch = (name) => wizard.touched.add(name);
  const msrpMode = rules.priceRule === "Msrp";

  /** The limit of one chosen result under the rules as they are now. */
  const limitOf = (item) => {
    const fixed = Number(rules.maxPrice) || 0;
    if (msrpMode && item.msrp) return Math.round(item.msrp * (100 + (Number(rules.tolerance) || 0))) / 100;
    return fixed > 0 ? fixed : null;
  };

  const info = h("p", { class: "muted small price-info" });
  const renderInfo = () => {
    const ok = chosen.filter((item) => item.inStock && item.price !== null && limitOf(item) !== null && item.price <= limitOf(item) && (!rules.stores.size || rules.stores.has(item.storeName)));
    const count = new Set(ok.map((item) => item.storeName)).size;
    info.replaceChildren();
    append(info, [prices.length
      ? [`They cost `, h("span", { class: "mono strong" }, low === high ? money(low) : `${money(low)} – ${money(high)}`), `. `,
        `With these rules it would alert now at `, h("strong", {}, `${count} ${count === 1 ? "store" : "stores"}`), "."]
      : "Nothing found yet to compare prices with."]);
  };
  renderInfo();

  // Price rule: MSRP + margin per kind, or one fixed maximum.
  const toleranceInput = h("input", {
    type: "number", min: -50, max: 300, step: 1, value: rules.tolerance, class: "mono price-input", "aria-label": "Margin over MSRP, in percent", disabled, "data-keep-focus": "wizard-tolerance",
    oninput: (event) => { rules.tolerance = event.target.value; touch("tolerance"); renderInfo(); renderLimits(); },
  });
  const priceInput = h("input", {
    type: "number", min: 0, step: "0.01", value: rules.maxPrice, class: "mono price-input", "aria-label": msrpMode ? "Max for types without MSRP, in euros" : "Max price in euros",
    disabled, "data-keep-focus": "wizard-price", placeholder: msrpMode ? "—" : "",
    oninput: (event) => { rules.maxPrice = event.target.value; touch("maxPrice"); renderInfo(); renderLimits(); },
  });
  const limits = h("div", { class: "limits compact" });
  const renderLimits = () => {
    const kinds = [...new Set(chosen.map((item) => item.kind).filter(Boolean))];
    limits.replaceChildren(...kinds.sort((a, b) => kindOrder(a) - kindOrder(b)).map((kind) => {
      const item = chosen.find((candidate) => candidate.kind === kind);
      const limit = limitOf(item);
      return h("div", { class: "limit" }, h("span", {}, item.kindLabel || kindLabel(kind)),
        h("strong", { class: "mono" }, limit ? `up to ${money(limit)}` : "doesn't alert"),
        h("small", {}, item.msrp ? `MSRP ${money(item.msrp)}` : "no MSRP"));
    }));
  };
  renderLimits();

  const storeChips = h("div", { class: "store-picks", role: "group", "aria-label": "Watch in" },
    enabledStores().filter((store) => store.platform !== "Manual").map((store) => {
      const on = rules.stores.has(store.name);
      return h("button", {
        type: "button", class: `pick-chip ${on ? "on" : ""}`, "aria-pressed": on ? "true" : "false", disabled,
        onclick: (event) => {
          if (rules.stores.has(store.name)) rules.stores.delete(store.name); else rules.stores.add(store.name);
          touch("stores");
          const now = rules.stores.has(store.name);
          event.currentTarget.classList.toggle("on", now);
          event.currentTarget.setAttribute("aria-pressed", now ? "true" : "false");
        },
      }, store.name);
    }));

  const request = () => ({
    name: rules.name.trim(), enabled: true, storeNames: [...rules.stores], searchQuery: wizardQuery(wizard),
    requiredKeywords: rules.required, excludedKeywords: rules.excluded, maxPrice: Number(rules.maxPrice) || 0,
    priceRule: rules.priceRule, msrpTolerancePercent: Number(rules.tolerance) || 0, kinds: [...wizard.kinds], setIds: [...wizard.setIds],
    language: wizard.language, game: wizard.game,
  });

  const save = async () => {
    wizard.errors = null;
    const name = rules.name.trim();
    let id = slugify(name || wizardQuery(wizard)) || "product";
    const taken = new Set(state.tasks.map((task) => task.id.toLowerCase()));
    for (let suffix = 2; taken.has(id.toLowerCase()); suffix++) id = `${slugify(name || wizardQuery(wizard)).slice(0, 36)}-${suffix}`;
    wizard.saving = true;
    render();
    try {
      await post("/stocktask/save", { isNew: true, id, ...request() });
      await reloadConfiguration();
      state.wizard = null;
      toast(`Watching “${name}”`, "success");
      post("/monitor/run").then(() => setTimeout(refresh, 700)).catch(() => { /* the next cycle will do */ });
      go("watched", id);
    } catch (error) {
      wizard.saving = false;
      wizard.errors = error.errors || [error.message];
      render();
    }
  };

  const openFullForm = () => openTaskDrawer({ id: "", ...request() }, true);

  return h("div", { class: `card rules-panel ${disabled ? "disabled" : ""}` },
    h("h2", {}, "Price and stores"),
    h("p", { class: "muted small" }, disabled ? "Search first to see what it costs now." : "Suggested from what the stores have. Adjust if needed."),
    field("Name", textInput(rules.name, (value) => { rules.name = value; touch("name"); }, { disabled, placeholder: "e.g. 30th Celebration Booster Bundle", "data-keep-focus": "wizard-name" })),
    h("div", { class: "field" },
      h("span", { class: "field-label" }, "Price"),
      segmented([["Msrp", "MSRP + margin"], ["MaxPrice", "Fixed price"]], rules.priceRule, (value) => { rules.priceRule = value; touch("priceRule"); render(); }, "Price rule"),
      msrpMode
        ? [h("div", { class: "price-head" }, h("span", { class: "muted small" }, "Alerts up to each type's MSRP plus"),
          h("label", { class: "price-box" }, toleranceInput, h("span", { "aria-hidden": "true" }, "%"))),
          limits,
          h("div", { class: "price-head" }, h("span", { class: "muted small" }, "Types without MSRP: up to (optional)"),
            h("label", { class: "price-box" }, priceInput, h("span", { "aria-hidden": "true" }, "€")))]
        : h("div", { class: "price-head" }, h("span", { class: "muted small" }, "Alerts up to"),
          h("label", { class: "price-box" }, priceInput, h("span", { "aria-hidden": "true" }, "€"))),
      info),
    field("Watch in", storeChips, rules.stores.size ? null : "None ticked = every active store."),
    h("details", { class: "why", open: rules.required.length > 0 || rules.excluded.length > 0 }, h("summary", {}, "Extra words (optional)"),
      field("Must have all", keywordEditor(rules.required, "accent", () => touch("required"), "Must have all"), "Alternatives with | and * for the start of a word."),
      field("Ignore if it has", keywordEditor(rules.excluded, "red", () => touch("excluded"), "Ignore if it has"))),
    wizard.errors ? errorList(wizard.errors) : null,
    h("div", { class: "rules-actions" },
      button(wizard.saving ? "Saving…" : "Start watching", { kind: "primary big block", disabled: disabled || wizard.saving, onClick: save }),
      button("Open in the full form", { kind: "block", disabled, onClick: openFullForm })));
}
