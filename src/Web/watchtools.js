/* Watch Tools for Jellyfin: Watchlist, Hidden list, Watch History, My Ratings and TV recommendations.
 *
 * Page: one Plugin Pages page ("Watch Tools") with four tabs. The server sends a small HTML fragment
 *   (/WatchTools/pages/...) that calls window.watchToolsPages.page(root, name). name is a tab
 *   (watchlist, history, ratings, hidden), or "watchtools" for the last tab used. A tab loads when opened.
 * Hidden: saved on the server (/WatchTools/hidden). Hidden items are removed from home and library pages.
 * Watchlist: saved on the server (/WatchTools/watchlist). The home row is a Home Screen Sections row
 *   (WatchlistSectionHandler.cs). This script adds the item page button and the Watchlist tab.
 * My Ratings: a 5-star bar (half stars) on item pages, saved as the Jellyfin user rating (UserData.Rating).
 *   Jellyfin cannot sort by it, so the tab gets sorted ids from /WatchTools/ratings.
 * TV recommendations: "Because you watched ..." rows on the Suggestions tab of TV libraries.
 * Cards are built by hand with jellyfin-web's card classes. */
(function () {
  'use strict';
  if (window.__watchTools) return;
  window.__watchTools = true;

  var ITEM_TYPES = ['Movie', 'Series', 'Season', 'Episode'];
  var WATCH_TYPES = ['Movie', 'Series', 'Episode'];

  /* ---------- styles ---------- */
  var style = document.createElement('style');
  style.textContent = [
    /* X button on cards */
    '.wt-remove{position:absolute;top:.225em;right:.225em;z-index:6;width:1.4em;height:1.4em;' +
      'border:0;border-radius:100em;background:rgba(0,0,0,.7);color:rgba(255,255,255,.76);' +
      'cursor:pointer;font-size:1.3em;line-height:1;display:flex;align-items:center;' +
      'justify-content:center;padding:0;margin:0;opacity:0;transition:opacity .2s;pointer-events:none}',
    '.card:hover .wt-remove,.card:focus-within .wt-remove,.wt-remove:focus-visible{opacity:1;pointer-events:auto}',
    '@media (hover:none){.wt-remove.wt-unhide{opacity:1;pointer-events:auto}}',   /* Hidden page: no hover, so keep Unhide visible */
    '.wt-remove:hover{background:#c0392b;color:#fff}',
    /* card hover icons: with the extra Watchlist icon, spread four icons over the full width */
    '.wt-br4{left:0;right:0;width:auto;box-sizing:border-box;padding-left:.6em;padding-right:.6em;justify-content:space-evenly}',
    '.wt-cardwatch.wt-on .material-icons,.wt-watch.wt-on .material-icons{color:var(--jf-palette-primary-main,#00a4dc)}',
    /* tab content */
    '.wt-tabs{display:flex;flex-wrap:wrap;gap:.2em;margin:0 0 1.5em 0;border-bottom:1px solid rgba(128,128,128,.4)}',
    '.wt-tab{border:0;border-bottom:3px solid transparent;margin-bottom:-1px;background:none;color:inherit;' +
      'opacity:.65;cursor:pointer;font-size:1.1em;padding:.6em 1em}',
    '.wt-tab:hover,.wt-tab[aria-selected=true]{opacity:1}',
    '.wt-tab[aria-selected=true]{border-bottom-color:#00a4dc}',
    '.wt-tab:focus-visible{outline:2px solid #00a4dc}',
    /* Manage button: the X buttons on the page are off until Manage is on (no accidental taps) */
    '.wt-manage{margin-left:auto;align-self:center;border:1px solid rgba(128,128,128,.5);border-radius:var(--jf-shape-borderRadius);background:none;' +
      'color:inherit;cursor:pointer;font-size:1em;padding:.35em 1em;margin-bottom:.4em}',
    '.wt-manage[aria-pressed=true]{background:#c0392b;border-color:#c0392b;color:#fff}',
    '.wt-manage:focus-visible{outline:2px solid #00a4dc}',
    '.wt-tabcontent .wt-remove.wt-unhide{display:none}',
    '.wt-managing .wt-tabcontent .wt-remove.wt-unhide{display:flex;opacity:1;pointer-events:auto}',
    '.wt-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(9em,1fr));gap:2.4em 1.4em}',
    /* episodes: native overflowBackdropCard size (set by the web client CSS), wrapping instead of scrolling */
    '.wt-flow{display:flex;flex-wrap:wrap;gap:2.4em .6em}',
    '.wt-flow .cardBox{margin:0 0 .3em 0}',
    '.wt-grid .card{width:100%}',
    '.wt-grid .cardBox{margin:0 0 .3em 0}',
    '.wt-cell{display:flex;flex-direction:column;min-width:0}',
    '.wt-remove.wt-unhide{background:rgba(192,57,43,.9);color:#fff}',
    '.wt-remove.wt-unhide:hover{background:#e74c3c}',
    '.wt-sortbar{display:flex;align-items:center;gap:.6em;margin:0 0 1.5em 0}',
    '.wt-sortbar select{background:#333;color:#fff;border:1px solid rgba(128,128,128,.4);border-radius:.3em;padding:.4em .6em;font-size:1em}',
    '.wt-empty{opacity:.7}',
    '.wt-eye{font-size:1.15em;vertical-align:middle;margin-right:.1em}',
    '.wt-section{margin:0 0 2.5em 0}',
    '.wt-heading{margin:0 0 .8em 0;font-size:1.3em;font-weight:500}',
    /* rating bar on item pages */
    /* own line under the buttons (the button row is a flex row, so it must wrap) */
    '.wt-wrap{flex-wrap:wrap}',
    '.wt-rating{display:flex;justify-content:flex-end;align-items:center;flex:0 0 100%;width:100%;gap:.15em;margin-top:-1.4em;padding-right:.9em;box-sizing:border-box}',
    '@media (max-width:50em){.wt-rating{justify-content:center;padding-right:0;margin-top:1em}}',
    '.wt-rating .wt-starwrap{position:relative;display:inline-block;line-height:1;transition:transform .12s}',
    '.wt-rating .wt-starwrap:hover{transform:scale(1.18)}',
    '.wt-rating .wt-star{display:block;font-size:2em;color:#9a9a9a;opacity:.55;transition:color .12s,opacity .12s}',
    '.wt-rating .wt-star.on{color:#f5b50a;opacity:1;text-shadow:0 0 .35em rgba(245,181,10,.35)}',
    '.wt-rating .wt-half{position:absolute;top:0;bottom:0;width:50%;border:0;background:none;padding:0;margin:0;cursor:pointer}',
    '.wt-rating .wt-half.left{left:0}',
    '.wt-rating .wt-half.right{right:0}',
    '.wt-rating .wt-half:disabled{cursor:default}',
    '.wt-rating .wt-half:focus-visible{outline:2px solid #00a4dc}',
    '.wt-star-icon{font-size:1.15em;vertical-align:middle;color:#f5b50a}',
    '.wt-more{display:block;margin:1.5em auto;border:0;background:#333;color:#fff;border-radius:.3em;padding:.5em 1em;cursor:pointer;font-size:1em}',
    /* TV recommendations on the TV library Suggestions tab */
    '.wt-tvrecs{margin-top:1em}',
    '.wt-recsection{margin:0 0 1.5em 0}',
    '.wt-row{display:flex;gap:.9em;overflow-x:auto;padding-bottom:1em;scrollbar-width:none}',
    '.wt-row::-webkit-scrollbar{display:none}',
    '.wt-row .card{flex:0 0 auto;width:10.5em}',
    '.wt-head{display:flex;align-items:center;justify-content:space-between}',
    '.wt-head .sectionTitle{margin:0}',
    '.wt-arrows{display:flex;gap:.2em}',
    '.wt-arrow{border:0;background:none;color:inherit;cursor:pointer;padding:.2em;border-radius:100em;line-height:1;display:flex}',
    '.wt-arrow .material-icons{font-size:2em}',
    '.wt-arrow:hover:not(:disabled){background:rgba(128,128,128,.25)}',
    '.wt-arrow:disabled{opacity:.3;cursor:default}',
    '.wt-arrow:focus-visible{outline:2px solid #00a4dc}',
    '@media (hover:none){.wt-arrows{display:none}}'
  ].join('\n');
  document.head.appendChild(style);

  /* ---------- small helpers ---------- */
  function client() { return window.ApiClient; }
  function userId() { return client() && client().getCurrentUserId && client().getCurrentUserId(); }
  function noop() { /* ignore */ }

  /* ---------- Admin settings: which features are on (Dashboard > Plugins > Watch Tools) ---------- */
  var features = { watchlist: true, history: true, ratings: true, hidden: true };   /* all on until the server says */
  var featuresAt = 0;
  var featuresLoading = null;

  function loadConfig() {
    if (featuresLoading) return featuresLoading;
    if (Date.now() - featuresAt < 30000) return Promise.resolve();
    featuresAt = Date.now();
    featuresLoading = client().getJSON(client().getUrl('WatchTools/config'))
      .then(function (c) {
        ['watchlist', 'history', 'ratings', 'hidden'].forEach(function (k) { features[k] = !c || c[k] !== false; });
      })
      .catch(noop)
      .then(function () { featuresLoading = null; });
    return featuresLoading;
  }
  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined) e.textContent = text;
    return e;
  }
  function itemHref(it) { return '#/details?id=' + it.Id + '&serverId=' + it.ServerId; }
  function byName(a, b) {
    return (a.SortName || a.Name || '').localeCompare(b.SortName || b.Name || '', undefined, {
      sensitivity: 'base', numeric: true
    });
  }
  /* Episodes: by show, then season, then episode number. Everything else: by name. */
  function byShowEpisode(a, b) {
    if (a.Type !== 'Episode' || b.Type !== 'Episode') return byName(a, b);
    var s = (a.SeriesName || '').localeCompare(b.SeriesName || '', undefined, { sensitivity: 'base', numeric: true });
    if (s) return s;
    return ((a.ParentIndexNumber || 0) - (b.ParentIndexNumber || 0)) || ((a.IndexNumber || 0) - (b.IndexNumber || 0)) || byName(a, b);
  }
  function chunks(list, size) {
    var out = [];
    for (var i = 0; i < list.length; i += size) out.push(list.slice(i, i + size));
    return out;
  }

  /* Items with a small poster, in batches (the id list goes into the URL). */
  function fetchItems(ids) {
    var c = client();
    return Promise.all(chunks(ids, 50).map(function (part) {
      return c.getJSON(c.getUrl('Items', {
        userId: userId(),
        Ids: part.join(','),
        Recursive: true,
        Fields: 'PrimaryImageAspectRatio,ProductionYear',
        ImageTypeLimit: 1,
        EnableImageTypes: 'Primary'
      }));
    })).then(function (results) {
      return [].concat.apply([], results.map(function (r) { return (r && r.Items) || []; }));
    });
  }

  /* ---------- cards ---------- */
  /* Plugins cannot use jellyfin-web's cardBuilder, so cards are built by hand with its markup and classes.
   * Themes and custom CSS apply. */
  function cssUrl(u) { return 'url("' + u.replace(/"/g, '%22') + '")'; }

  function makeCard(it, shape) {
    var c = client();
    var card = el('div', 'card ' + shape + 'Card card-hoverable card-withuserdata');
    card.dataset.id = it.Id;
    card.dataset.type = it.Type;
    card.dataset.serverid = it.ServerId;
    card.dataset.isfolder = it.IsFolder ? 'true' : 'false';
    if (it.MediaType) card.dataset.mediatype = it.MediaType;

    var box = el('div', 'cardBox');
    var scalable = el('div', 'cardScalable');
    scalable.appendChild(el('div', 'cardPadder cardPadder-' + shape.replace(/^overflow/i, '').toLowerCase()));

    var link = el('a', 'cardImageContainer coveredImage cardContent itemAction');
    link.href = itemHref(it);
    link.setAttribute('data-action', 'link');
    if (it.ImageTags && it.ImageTags.Primary) {
      link.style.backgroundImage = cssUrl(
        c.getImageUrl(it.Id, { type: 'Primary', maxHeight: 400, tag: it.ImageTags.Primary }));
    }
    scalable.appendChild(link);
    box.appendChild(scalable);

    var text = el('div', 'cardText cardTextCentered cardText-first');
    var name = el('bdi', '', it.Name);
    text.appendChild(name);
    box.appendChild(text);

    var sub = el('div', 'cardText cardTextCentered cardText-secondary');
    sub.appendChild(el('bdi', '', it.ProductionYear ? String(it.ProductionYear) : '\u00a0'));
    box.appendChild(sub);

    card.appendChild(box);
    return card;
  }

  /* ---------- Hidden list (server side) ---------- */
  var hidden = {};          /* itemId -> LastPlayedDate at the time of hiding */
  var hiddenFor = null;     /* user the list belongs to */
  var syncing = null;
  var lastSync = 0;
  var lastReconcile = 0;

  /* URL of one of the plugin lists ('hidden' or 'watchlist'), or of one item in it. */
  function listUrl(name, id, query) {
    return client().getUrl('WatchTools/' + name + (id ? '/' + id : ''), query);
  }

  function hiddenUrl(id, query) { return listUrl('hidden', id, query); }

  function hide(id) {
    return client().getItem(userId(), id).then(function (item) {
      var played = (item.UserData && item.UserData.LastPlayedDate) || '';
      return client().ajax({ type: 'POST', url: hiddenUrl(id, { lastPlayed: played }) })
        .then(function () { hidden[id] = played; });
    });
  }

  function unhide(id) {
    return client().ajax({ type: 'DELETE', url: hiddenUrl(id) }).then(function () { delete hidden[id]; });
  }

  /* An item leaves the list when it was played again (LastPlayedDate changed) or no longer exists. */
  function reconcile() {
    var ids = Object.keys(hidden);
    if (!ids.length) return Promise.resolve();
    return fetchItems(ids).then(function (items) {
      var found = {};
      items.forEach(function (it) { found[it.Id] = it; });
      ids.forEach(function (id) {
        var it = found[id];
        var played = (it && it.UserData && it.UserData.LastPlayedDate) || '';
        if (!it || played !== (hidden[id] || '')) unhide(id).catch(noop);
      });
    });
  }

  /* Load the list from the server (at most every 10 s), then clean it. */
  function sync(force) {
    if (hiddenFor !== userId()) { hidden = {}; hiddenFor = userId(); lastSync = 0; lastReconcile = 0; }
    if (syncing) return syncing;
    if (!force && Date.now() - lastSync < 10000) return Promise.resolve();
    lastSync = Date.now();
    syncing = client().getJSON(hiddenUrl())
      .then(function (map) {
        hidden = map || {};
        if (Date.now() - lastReconcile < 5 * 60 * 1000) return;   /* the check asks the server about every hidden item */
        lastReconcile = Date.now();
        return reconcile();
      })
      .catch(noop)
      .then(function () { syncing = null; });
    return syncing;
  }

  /* ---------- Home and library pages: X button and hiding ---------- */
  function pageCards() {
    return Array.prototype.filter.call(
      document.querySelectorAll('.page:not(.hide) .card[data-id]'),
      function (card) {
        if (card.closest('.wt-page-root')) return false;   /* our own pages */
        return !card.dataset.type || ITEM_TYPES.indexOf(card.dataset.type) >= 0;
      }
    );
  }

  /* The round X button of the cards and pages. onClick(btn) runs on click; it must enable btn again when it fails. */
  function xButton(cls, label, onClick) {
    var btn = el('button', cls, '\u2715');
    btn.type = 'button';
    btn.title = label;
    btn.setAttribute('aria-label', label);
    btn.addEventListener('click', function (e) {
      e.stopPropagation();
      e.preventDefault();
      btn.disabled = true;
      onClick(btn);
    });
    return btn;
  }

  function addRemoveButtons(cards) {
    cards.forEach(function (card) {
      /* Some pages put a card inside another card. Only the innermost gets a button. */
      if (card.querySelector('.card[data-id]')) return;
      /* .cardScalable is always position:relative, so the X lands on the poster edge. */
      var host = card.querySelector('.cardScalable') || card.querySelector('.cardBox') || card;
      if (host.querySelector('.wt-remove')) return;   /* survives Jellyfin's re-render */
      host.appendChild(xButton('wt-remove', 'Hide', function (btn) {
        hide(card.dataset.id).then(function () { hideCards(); }).catch(function () { btn.disabled = false; });
      }));
    });
  }

  /* ---------- Cards: Watchlist toggle in the hover icons (next to played / favorite / more) ---------- */
  var wl = {};              /* itemId (no dashes, lower case) -> date added */
  var wlFor = null;
  var wlAt = 0;
  var wlLoading = null;

  function wlKey(id) { return String(id).replace(/-/g, '').toLowerCase(); }

  function loadWl() {
    if (wlFor !== userId()) { wl = {}; wlFor = userId(); wlAt = 0; }
    if (wlLoading) return wlLoading;
    if (Date.now() - wlAt < 10000) return Promise.resolve();
    wlAt = Date.now();
    wlLoading = getWatchlist().then(function (m) { wl = m; }).catch(noop).then(function () { wlLoading = null; });
    return wlLoading;
  }

  function paintCardWatch() {
    Array.prototype.forEach.call(document.querySelectorAll('.wt-cardwatch'), function (btn) {
      var on = wl[wlKey(btn.dataset.wtId)] !== undefined;
      var text = on ? 'Remove from Watchlist' : 'Add to Watchlist';
      btn.classList.toggle('wt-on', on);
      btn.querySelector('.material-icons').textContent = on ? 'bookmark' : 'bookmark_border';
      btn.title = text;
      btn.setAttribute('aria-label', text);
    });
  }

  function addCardWatchButtons(cards) {
    cards.forEach(function (card) {
      if (WATCH_TYPES.indexOf(card.dataset.type) < 0) return;
      if (card.querySelector('.card[data-id]')) return;
      var bar = card.querySelector('.cardOverlayButton-br');
      if (!bar || bar.querySelector('.wt-cardwatch')) return;
      var btn = el('button', 'cardOverlayButton cardOverlayButton-hover paper-icon-button-light wt-cardwatch');
      btn.type = 'button';
      btn.dataset.wtId = card.dataset.id;
      btn.appendChild(el('span', 'material-icons', 'bookmark_border'));
      btn.addEventListener('click', function (e) {
        e.stopPropagation();
        e.preventDefault();
        var key = wlKey(card.dataset.id);
        var on = wl[key] !== undefined;
        btn.disabled = true;
        (on ? removeFromWatchlist(card.dataset.id) : addToWatchlist(card.dataset.id)).then(function () {
          if (on) delete wl[key]; else wl[key] = new Date().toISOString();
          paintCardWatch();
        }).catch(noop).then(function () { btn.disabled = false; });
      });
      bar.classList.add('wt-br4');
      bar.insertBefore(btn, bar.lastElementChild);   /* before the three-dots button */
    });
    paintCardWatch();
  }

  /* cards: the cards to check. Left out (or not a list), the cards of the page are looked up. */
  function hideCards(cards) {
    (Array.isArray(cards) ? cards : pageCards()).forEach(function (card) {
      if (hidden[card.dataset.id] !== undefined) {
        card.style.display = 'none';
        card.dataset.wtHid = '1';
      } else if (card.dataset.wtHid) {
        card.style.display = '';
        delete card.dataset.wtHid;
      }
    });
    Array.prototype.forEach.call(document.querySelectorAll('.wt-recsection'), function (sec) {
      var cards = sec.querySelectorAll('.card');
      sec.style.display = cards.length && !sec.querySelector('.card:not([data-wt-hid])') ? 'none' : '';
    });
  }

  /* ---------- The page: four tabs (shown by the Plugin Pages plugin) ---------- */
  var PAGE_SIZE = 60;

  /* Episodes and seasons: series name on top, episode (or season) name under it.
   * Episodes show the series poster, not the wide episode image. */
  function episodeFix(card, it, keepImage) {
    var first = card.querySelector('.cardText-first bdi');
    var second = card.querySelector('.cardText-secondary bdi');
    if (it.Type === 'Season') {
      first.textContent = it.SeriesName || it.Name;
      second.textContent = it.Name;
    } else if (it.Type === 'Episode') {
      first.textContent = it.SeriesName || it.Name;
      var code = (it.ParentIndexNumber != null && it.IndexNumber != null)
        ? 'S' + it.ParentIndexNumber + 'E' + it.IndexNumber + ' · ' : '';
      second.textContent = code + it.Name;
      if (!keepImage && it.SeriesId && it.SeriesPrimaryImageTag) {
        card.querySelector('.cardImageContainer').style.backgroundImage = cssUrl(
          client().getImageUrl(it.SeriesId, { type: 'Primary', maxHeight: 400, tag: it.SeriesPrimaryImageTag }));
      }
    }
  }

  /* A card with an extra line under it: icon (a material icon name) and text. */
  function infoCard(it, icon, iconClass, text, tip, wide) {
    var card = makeCard(it, wide ? 'overflowBackdrop' : 'portrait');   /* wide: horizontal episode card */
    episodeFix(card, it, wide);
    var line = el('div', 'cardText cardTextCentered cardText-secondary');
    var bdi = el('bdi');
    if (text) {
      var ic = el('span', 'material-icons ' + iconClass, icon);
      ic.setAttribute('aria-hidden', 'true');
      bdi.appendChild(ic);
      bdi.appendChild(document.createTextNode(' ' + text));
      line.title = tip;
      line.setAttribute('aria-label', tip);
    } else {
      bdi.textContent = ' ';
    }
    line.appendChild(bdi);
    card.querySelector('.cardBox').appendChild(line);
    return card;
  }

  /* A "Sort by" dropdown. options: [[value, label], ...]. */
  function sortBar(options, current, onChange) {
    var bar = el('div', 'wt-sortbar');
    bar.appendChild(el('label', '', 'Sort by'));
    var sel = el('select');
    options.forEach(function (o) {
      var opt = el('option', '', o[1]);
      opt.value = o[0];
      if (o[0] === current) opt.selected = true;
      sel.appendChild(opt);
    });
    sel.addEventListener('change', function () { onChange(sel.value); });
    bar.appendChild(sel);
    return bar;
  }

  function isMovie(it) { return it.Type === 'Movie'; }

  /* A section heading with a count: "Movies (12)". n = null shows no count yet. */
  function makeHeading(title) {
    var h = el('h2', 'wt-heading', title);
    h.dataset.title = title;
    return h;
  }
  function setCount(h, n) { h.textContent = h.dataset.title + (n == null ? '' : ' (' + n + ')'); }

  /* Hidden and Watchlist: all items load at once into a Movies and a TV Shows section.
   * cellFor(it, changed) makes one cell. A cell calls changed() after it removes itself:
   * empty sections go away, and emptyText shows when nothing is left. */
  function showSections(body, items, emptyText, cellFor, sorter, splitEpisodes) {
    function changed() {
      Array.prototype.forEach.call(body.querySelectorAll('.wt-section'), function (s) {
        var n = s.querySelectorAll('.wt-cell').length;
        if (!n) s.remove(); else setCount(s.querySelector('.wt-heading'), n);
      });
      if (!body.querySelector('.wt-section')) { body.className = 'wt-empty'; body.textContent = emptyText; }
    }

    body.className = '';
    body.textContent = '';
    var kinds = splitEpisodes
      ? [{ title: 'Movies', pick: isMovie },
         { title: 'TV Shows', pick: function (it) { return it.Type !== 'Movie' && it.Type !== 'Episode'; } },
         { title: 'Episodes', pick: function (it) { return it.Type === 'Episode'; } }]
      : [{ title: 'Movies', pick: isMovie },
         { title: 'TV Shows', pick: function (it) { return !isMovie(it); } }];
    kinds.forEach(function (kind) {
      var list = items.filter(kind.pick).sort(sorter || byName);
      if (!list.length) return;
      var section = el('section', 'wt-section');
      var heading = makeHeading(kind.title);
      setCount(heading, list.length);
      section.appendChild(heading);
      var grid = el('div', kind.title === 'Episodes' ? 'wt-flow' : 'wt-grid');
      list.forEach(function (it) { grid.appendChild(cellFor(it, changed)); });
      section.appendChild(grid);
      body.appendChild(section);
    });
    changed();
  }

  function plainCell(card) {
    var cell = el('div', 'wt-cell');
    cell.appendChild(card);
    return cell;
  }

  /* A card in a cell, with a red X (shown on hover) that removes the item from a list.
   * removeFn(id) returns a promise. When it works, the cell goes away and changed() runs. */
  function removableCell(card, it, label, removeFn, changed) {
    var cell = plainCell(card);
    var btn = xButton('wt-remove wt-unhide', label, function () {
      removeFn(it.Id).then(function () { cell.remove(); changed(); }).catch(function () { btn.disabled = false; });
    });
    (card.querySelector('.cardScalable') || card.querySelector('.cardBox') || card).appendChild(btn);
    return cell;
  }

  /* What Watch History and My Ratings sections share: heading, grid, "Load more" button, cell removal.
   * makeCell(it) makes one cell. The caller sets base.load (loads the next batch, returns a promise).
   * showPaged sets base.onEmpty. */
  function sectionBase(title, gridClass, makeCell) {
    var section = el('section', 'wt-section');
    var heading = makeHeading(title);
    section.appendChild(heading);
    var grid = null, moreBtn = null;
    var base = { node: section, heading: heading, load: null, onEmpty: null };

    base.add = function (items) {
      if (!items.length) return;
      if (!grid) { grid = el('div', gridClass); section.appendChild(grid); }
      items.forEach(function (it) { grid.appendChild(makeCell(it)); });
    };
    base.cellCount = function () { return grid ? grid.children.length : 0; };

    /* Removes the old "Load more" button. With onMore (returns a promise), adds a new one. */
    base.more = function (onMore) {
      if (moreBtn) { moreBtn.remove(); moreBtn = null; }
      if (!onMore) return;
      var btn = el('button', 'wt-more', 'Load more');
      btn.type = 'button';
      btn.addEventListener('click', function () {
        btn.disabled = true;
        onMore().catch(function () { btn.disabled = false; });
      });
      moreBtn = btn;
      section.appendChild(btn);
    };

    /* A cell was removed: if the section has no cell left, read the next batch or drop the section. */
    base.cellRemoved = function () {
      if (section.querySelector('.wt-cell')) return;
      if (moreBtn) { moreBtn.disabled = true; base.load().catch(noop); return; }
      section.remove();
      if (base.onEmpty) base.onEmpty();
    };
    return base;
  }

  /* A cell for a card. With removal = { label, fn } the cell has a red X that calls fn(id). */
  function sectionCell(card, it, removal, removed) {
    return removal ? removableCell(card, it, removal.label, removal.fn, removed) : plainCell(card);
  }

  /* Watch History: Jellyfin pages the items, PAGE_SIZE at a time. A section (Movies or TV Shows)
   * reads the query steps one after the other. keep(it) can skip items. load() resolves with the
   * number of cells shown, so the page can leave out an empty section. */
  function pagedSection(title, types, steps, cardFor, keep, removal) {
    var step = 0, start = 0, count = null;
    var base = sectionBase(title, 'wt-grid', function (it) { return sectionCell(cardFor(it), it, removal, removed); });
    base.load = load;

    /* a cell was removed: fix the count and the paging */
    function removed() {
      start = Math.max(0, start - 1);   /* the server list got shorter, so the next page starts one earlier */
      if (count !== null) setCount(base.heading, --count);
      base.cellRemoved();
    }

    function load() {
      var c = client();
      var query = {
        userId: userId(),
        Recursive: true,
        IncludeItemTypes: types,
        StartIndex: start,
        Limit: PAGE_SIZE,
        Fields: 'PrimaryImageAspectRatio,ProductionYear',
        ImageTypeLimit: 1,
        EnableImageTypes: 'Primary'
      };
      Object.keys(steps[step]).forEach(function (k) { query[k] = steps[step][k]; });

      return c.getJSON(c.getUrl('Items', query)).then(function (res) {
        var items = (res && res.Items) || [];
        var total = (res && res.TotalRecordCount) || 0;
        start += items.length;
        if (count === null && steps.length === 1 && !keep) { count = total; setCount(base.heading, count); }
        var stepDone = !items.length || start >= total;
        var finished = stepDone && step === steps.length - 1;
        if (stepDone && !finished) { step++; start = 0; }

        var show = keep ? items.filter(keep) : items;
        base.add(show);
        base.more(null);
        if (finished) return base.cellCount();
        if (!show.length) return load();   /* nothing to show in this batch: read the next one */
        base.more(load);
        return base.cellCount();
      });
    }

    return base;
  }

  function showPaged(body, sections, emptyText, errorText) {
    sections.forEach(function (s) {
      s.onEmpty = function () {
        if (!body.querySelector('.wt-section')) { body.className = 'wt-empty'; body.textContent = emptyText; }
      };
    });
    Promise.all(sections.map(function (s) { return s.load(); })).then(function (counts) {
      if (!counts.some(function (n) { return n > 0; })) { body.textContent = emptyText; return; }
      body.className = '';
      body.textContent = '';
      sections.forEach(function (s, i) { if (counts[i] > 0) body.appendChild(s.node); });
    }).catch(function () { body.textContent = errorText; });
  }

  /* ----- the four tabs: each one fills the empty element "body" ----- */

  /* Watchlist: items on the user's watchlist that are not watched yet. Same data as the Home Screen Sections row. */
  var watchlistOrder = 'name';
  function renderWatchlist(body) {
    var EMPTY = 'Nothing on your watchlist.';

    getWatchlist().then(function (map) {
      var ids = Object.keys(map);
      if (!ids.length) { body.textContent = EMPTY; return; }
      var added = {};   /* item id (no dashes) -> date added */
      ids.forEach(function (id) { added[wlKey(id)] = map[id]; });

      return fetchItems(ids).then(function (items) {
        function sorter() {
          if (watchlistOrder === 'name') return byShowEpisode;
          return function (a, b) {
            var x = added[wlKey(a.Id)] || '', y = added[wlKey(b.Id)] || '';
            if (x === y) return byShowEpisode(a, b);
            return (x < y) === (watchlistOrder === 'oldest') ? -1 : 1;
          };
        }

        body.className = '';
        body.textContent = '';
        var results = el('div', 'wt-empty');
        function draw() {
          showSections(results, items, EMPTY, function (it, changed) {
            var wide = it.Type === 'Episode';   /* episodes: horizontal card with the episode's own image */
            var card = makeCard(it, wide ? 'overflowBackdrop' : 'portrait');
            episodeFix(card, it, wide);   /* series name on top, episode under it */
            return removableCell(card, it, 'Remove from Watchlist', function (id) {
              return removeFromWatchlist(id).then(function () {
                delete wl[wlKey(id)];
                items = items.filter(function (x) { return x.Id !== id; });   /* so a new sort does not bring it back */
              });
            }, changed);
          }, sorter(), true);   /* true: episodes get their own section */
        }
        body.appendChild(sortBar([['name', 'Alphabetical'], ['newest', 'Date added: newest'], ['oldest', 'Date added: oldest']],
          watchlistOrder, function (v) { watchlistOrder = v; draw(); }));
        body.appendChild(results);
        draw();
      });
    }).catch(function () { body.textContent = 'Could not load the watchlist.'; });
  }

  /* Takes the item out of Watch History. This resets its play count and last played date. */
  function markUnwatched(id) {
    var c = client();
    return c.ajax({ type: 'DELETE', url: c.getUrl('UserPlayedItems/' + id, { userId: userId() }) });
  }

  /* Watch History: played movies and episodes, newest first. */
  var historyOrder = 'Descending';
  function renderHistory(body) {
    body.className = '';
    body.textContent = '';
    body.appendChild(sortBar([['Descending', 'Newest first'], ['Ascending', 'Oldest first']], historyOrder,
      function (v) { historyOrder = v; renderHistory(body); }));
    var results = el('div', 'wt-empty', 'Loading...');
    body.appendChild(results);
    var steps = [{ Filters: 'IsPlayed', SortBy: 'DatePlayed', SortOrder: historyOrder }];
    function card(it) {
      var played = it.UserData && it.UserData.LastPlayedDate;
      var when = played ? new Date(played).toLocaleDateString(undefined, { dateStyle: 'medium' }) : '';
      return infoCard(it, 'visibility', 'wt-eye', when, 'Watched ' + when);   /* eye icon instead of the word "Watched" */
    }
    var removal = { label: 'Mark as unwatched', fn: markUnwatched };
    showPaged(results, [pagedSection('Movies', 'Movie', steps, card, null, removal),
                     pagedSection('TV Shows', 'Episode', steps, card, null, removal)],
      'No watch history yet.', 'Could not load the watch history.');
  }

  /* My Ratings: items the user rated. The plugin endpoint WatchTools/ratings returns their ids sorted
   * (Jellyfin cannot sort by the user's rating). Items load PAGE_SIZE ids at a time. */
  var ratingsOrder = 'name';

  function ratedSection(title, type, order, cardFor, reuse) {
    var ids = null, shown = 0, total = 0;
    var removal = { label: 'Clear my rating', fn: function (id) { return saveRating(id, 0); } };
    var base = sectionBase(title, type === 'episodes' ? 'wt-flow' : 'wt-grid',
      function (it) { return sectionCell(cardFor(it), it, removal, removed); });
    base.load = load;

    /* a rating was cleared: fix the count. (The id list stays as it is, so paging is not affected.) */
    function removed() {
      setCount(base.heading, --total);
      base.cellRemoved();
    }

    function load() {
      var c = client();
      var idsReady = ids ? Promise.resolve(ids) : c.getJSON(c.getUrl('WatchTools/ratings', { type: type, order: order, cached: !!reuse }))
        .then(function (list) { ids = list || []; total = ids.length; setCount(base.heading, total); return ids; });
      return idsReady.then(function (all) {
        var part = all.slice(shown, shown + PAGE_SIZE);
        shown += part.length;
        return fetchItems(part).then(function (items) {
          var byId = {};
          items.forEach(function (it) { byId[wlKey(it.Id)] = it; });
          /* fetchItems does not keep the order, and the id may be written with or without dashes */
          base.add(part.map(function (id) { return byId[wlKey(id)]; }).filter(Boolean));
          base.more(shown < all.length ? load : null);
          return base.cellCount();
        });
      });
    }
    return base;
  }

  /* reuse: true when only the sort order changed, so the server can skip its library scan. */
  function renderRatings(body, reuse) {
    body.className = '';
    body.textContent = '';
    body.appendChild(sortBar([['name', 'Alphabetical'], ['desc', 'Rating: high to low'], ['asc', 'Rating: low to high']],
      ratingsOrder, function (v) { ratingsOrder = v; renderRatings(body, true); }));
    var results = el('div', 'wt-empty', 'Loading...');
    body.appendChild(results);

    function card(it) {
      var text = starText(ratingOf(it));
      return infoCard(it, 'star', 'wt-star-icon', text, 'Your rating: ' + text, it.Type === 'Episode');
    }
    showPaged(results, [ratedSection('Movies', 'movies', ratingsOrder, card, reuse),
                        ratedSection('TV Shows', 'tv', ratingsOrder, card, reuse),
                        ratedSection('Episodes', 'episodes', ratingsOrder, card, reuse)],
      'You have not rated anything yet.', 'Could not load your ratings.');
  }

  function renderHidden(body) {
    var EMPTY = 'Nothing is hidden.';

    sync(true).then(function () {
      var ids = Object.keys(hidden);
      if (!ids.length) { body.textContent = EMPTY; return; }
      return fetchItems(ids).then(function (items) {
        showSections(body, items, EMPTY, function (it, changed) {
          var card = makeCard(it, 'portrait');
          return removableCell(card, it, 'Remove from Hidden', unhide, changed);
        });
      });
    }).catch(function () { body.textContent = 'Could not load the hidden list.'; });
  }

  var TABS = [
    { id: 'watchlist', title: 'Watchlist', render: renderWatchlist },
    { id: 'history', title: 'Watch History', render: renderHistory },
    { id: 'ratings', title: 'My Ratings', render: renderRatings },
    { id: 'hidden', title: 'Hidden', render: renderHidden }
  ];

  /* The last tab used is remembered for this browser tab. Storage can fail (private mode). */
  function savedTab() { try { return sessionStorage.getItem('wt-tab'); } catch (e) { return null; } }
  function saveTab(id) { try { sessionStorage.setItem('wt-tab', id); } catch (e) { /* ignore */ } }

  /* only the tabs the admin left on */
  function activeTabs() { return TABS.filter(function (t) { return features[t.id]; }); }

  function tabById(id) {
    return activeTabs().filter(function (t) { return t.id === id; })[0];
  }

  /* name: a tab id (the Home Screen Sections link uses "watchlist"), or "watchtools" for the last tab used. */
  function renderPage(root, name) {
    if (!client()) return;
    loadConfig().then(function () { buildPage(root, name); });
  }

  function buildPage(root, name) {
    var tabs = activeTabs();
    root.textContent = '';
    if (!tabs.length) { root.appendChild(el('div', 'wt-empty', 'All Watch Tools features are turned off.')); return; }
    var current = tabById(name) || tabById(savedTab()) || tabs[0];
    var bar = el('div', 'wt-tabs');
    bar.setAttribute('role', 'tablist');
    var content = el('div', 'wt-tabcontent');
    root.appendChild(bar);
    root.appendChild(content);
    root.classList.remove('wt-managing');   /* every visit starts with the X buttons off */

    var buttons = tabs.map(function (tab) {
      var btn = el('button', 'wt-tab', tab.title);
      btn.type = 'button';
      btn.setAttribute('role', 'tab');
      btn.addEventListener('click', function () { open(tab); });
      bar.appendChild(btn);
      return btn;
    });

    var manage = el('button', 'wt-manage', 'Manage');
    manage.type = 'button';
    manage.setAttribute('aria-pressed', 'false');
    manage.title = 'Show or hide the X buttons';
    manage.addEventListener('click', function () {
      var on = !root.classList.contains('wt-managing');
      root.classList.toggle('wt-managing', on);
      manage.setAttribute('aria-pressed', on ? 'true' : 'false');
      manage.textContent = on ? 'Done' : 'Manage';
    });
    bar.appendChild(manage);

    /* Every visit builds a fresh body, so a slow load of an earlier tab cannot write into this one. */
    function open(tab) {
      saveTab(tab.id);
      tabs.forEach(function (t, i) { buttons[i].setAttribute('aria-selected', t === tab ? 'true' : 'false'); });
      var body = el('div', 'wt-empty', 'Loading...');
      content.textContent = '';
      content.appendChild(body);
      tab.render(body);
    }

    open(current);
  }

  window.watchToolsPages = { page: renderPage };

  /* ---------- My Rating (server side) ---------- */
  /* The value is Jellyfin's UserData.Rating (1-10, one point for each half star; 0 or empty = not rated). */
  function ratingOf(item) {
    var r = item && item.UserData && item.UserData.Rating;
    return r > 0 ? Math.min(10, Math.round(r)) : 0;
  }

  /* 7 -> "3.5" */
  function starText(v) { return (v / 2) + ''; }

  /* Save to Jellyfin's user data. value 0 clears the rating. */
  function saveRating(id, value) {
    var c = client();
    return c.ajax({
      type: 'POST',
      url: c.getUrl('UserItems/' + id + '/UserData', { userId: userId() }),
      data: JSON.stringify({ Rating: value }),
      contentType: 'application/json'
    });
  }

  /* ---------- Watchlist (server side) ---------- */
  /* itemId -> date added. Saved per user on the server, like the Hidden list. */
  function watchlistUrl(id) { return listUrl('watchlist', id); }

  function getWatchlist() {
    return client().getJSON(watchlistUrl()).then(function (map) { return map || {}; });
  }

  function addToWatchlist(id) {
    return client().ajax({ type: 'POST', url: watchlistUrl(id) });
  }

  function removeFromWatchlist(id) {
    return client().ajax({ type: 'DELETE', url: watchlistUrl(id) });
  }

  /* ---------- Item pages: Watchlist button and star rating ---------- */
  function currentItemId() {
    var m = /[?&]id=([0-9a-fA-F]+)/.exec(location.hash);
    return m && m[1];
  }

  /* Puts a button just left of the three-dots button. Appends it when that button is not there. */
  function placeBeforeMore(bar, btn) {
    var more = bar.querySelector('.btnMoreCommands');
    if (more && more.parentNode === bar) bar.insertBefore(btn, more); else bar.appendChild(btn);
  }

  /* Bookmark button next to the play buttons. `on` tells if the item is on the Watchlist. */
  function addWatchButton(bar, id, on) {
    var btn = el('button', 'wt-watch button-flat detailButton emby-button');
    btn.type = 'button';
    var icon = el('span', 'material-icons detailButton-icon');
    icon.setAttribute('aria-hidden', 'true');
    function paint() {
      icon.textContent = on ? 'bookmark' : 'bookmark_border';
      btn.classList.toggle('wt-on', on);
      var text = on ? 'Remove from Watchlist' : 'Add to Watchlist';
      btn.title = text;
      btn.setAttribute('aria-label', text);
    }
    paint();
    btn.appendChild(icon);
    btn.addEventListener('click', function () {
      btn.disabled = true;
      (on ? removeFromWatchlist(id) : addToWatchlist(id)).then(function () {
        on = !on;
        if (on) wl[wlKey(id)] = new Date().toISOString(); else delete wl[wlKey(id)];
        paint();
      }).finally(function () { btn.disabled = false; });
    });
    placeBeforeMore(bar, btn);
  }

  /* Hide / Unhide button next to the play buttons. Uses the same Hidden list as the cards. */
  function addHideButton(bar, item) {
    var id = item.Id;
    var btn = el('button', 'wt-hidebtn button-flat detailButton emby-button');
    btn.type = 'button';
    var icon = el('span', 'material-icons detailButton-icon');
    icon.setAttribute('aria-hidden', 'true');
    function isHidden() { return hidden[id] !== undefined; }
    function paint() {
      icon.textContent = isHidden() ? 'visibility' : 'visibility_off';
      var text = isHidden() ? 'Unhide' : 'Hide';
      btn.title = text;
      btn.setAttribute('aria-label', text);
    }
    paint();
    btn.appendChild(icon);
    btn.addEventListener('click', function () {
      btn.disabled = true;
      (isHidden() ? unhide(id) : hide(id)).then(function () { paint(); hideCards(); })
        .catch(noop)
        .then(function () { btn.disabled = false; });
    });
    placeBeforeMore(bar, btn);
  }

  /* 5-star bar (half stars) under the buttons. Each star has a left and a right half button.
   * The saved value is 1-10. Click a half again to clear. */
  function addRatingBar(bar, id, item) {
    var value = ratingOf(item);
    var box = el('div', 'wt-rating');
    box.setAttribute('role', 'group');
    box.setAttribute('aria-label', 'My rating');
    var icons = [];
    var buttons = [];

    function paint(v) {
      icons.forEach(function (ic, i) {
        var full = v >= 2 * (i + 1);
        var half = !full && v === 2 * (i + 1) - 1;
        ic.className = 'wt-star material-icons' + (full || half ? ' on' : '');
        ic.textContent = full ? 'star' : (half ? 'star_half' : 'star_border');
      });
    }

    for (var i = 1; i <= 5; i++) {
      var wrap = el('span', 'wt-starwrap');
      var icon = el('span', 'wt-star material-icons', 'star_border');
      icon.setAttribute('aria-hidden', 'true');
      wrap.appendChild(icon);
      icons.push(icon);
      [2 * i - 1, 2 * i].forEach(function (n, k) {
        var btn = el('button', 'wt-half ' + (k === 0 ? 'left' : 'right'));
        btn.type = 'button';
        btn.title = 'Rate ' + starText(n);
        btn.setAttribute('aria-label', 'Rate ' + starText(n));
        btn.addEventListener('mouseenter', function () { paint(n); });
        btn.addEventListener('focus', function () { paint(n); });
        btn.addEventListener('mouseleave', function () { paint(value); });
        btn.addEventListener('blur', function () { paint(value); });
        btn.addEventListener('click', function () {
          var next = (value === n) ? 0 : n;
          buttons.forEach(function (b) { b.disabled = true; });
          saveRating(id, next).then(function () { value = next; })
            .catch(noop)
            .then(function () {
              buttons.forEach(function (b) { b.disabled = false; });
              paint(value);
            });
        });
        buttons.push(btn);
        wrap.appendChild(btn);
      });
      box.appendChild(wrap);
    }
    paint(value);
    bar.parentNode.classList.add('wt-wrap');
    bar.parentNode.insertBefore(box, bar.nextSibling);
  }

  /* Adds the controls to an item page. The watchlist button is for movies, series and episodes.
   * The star bar is also for seasons. bar.dataset.wtItem is the item done and wtParts the number of
   * controls, so they are added again after Jellyfin re-renders the page. */
  function addItemPageControls() {
    var page = document.querySelector('#itemDetailPage:not(.hide)');
    var bar = page && page.querySelector('.mainDetailButtons');
    var id = currentItemId();
    if (!bar || !id) return;
    if (bar.dataset.wtBusy === id) return;
    var count = function () { return page.querySelectorAll('.wt-watch, .wt-hidebtn, .wt-rating').length; };
    if (bar.dataset.wtItem === id && count() === Number(bar.dataset.wtParts)) return;

    /* a new item or a re-rendered page: start clean */
    Array.prototype.forEach.call(page.querySelectorAll('.wt-watch, .wt-hidebtn, .wt-rating'), function (e) { e.remove(); });
    delete bar.dataset.wtItem;
    bar.dataset.wtBusy = id;

    client().getItem(userId(), id).then(function (item) {
      if (currentItemId() !== id || !item || ITEM_TYPES.indexOf(item.Type) < 0) return;
      return (features.hidden ? sync(false) : Promise.resolve()).then(function () {
        if (currentItemId() !== id) return;
        var watch = features.watchlist && WATCH_TYPES.indexOf(item.Type) >= 0;
        return (watch ? getWatchlist() : Promise.resolve(null)).then(function (list) {
          if (currentItemId() !== id) return;
          if (watch) addWatchButton(bar, id, list[wlKey(id)] !== undefined);
          if (features.hidden) addHideButton(bar, item);
          if (features.ratings) addRatingBar(bar, id, item);
        });
      });
    }).catch(noop).then(function () {
      delete bar.dataset.wtBusy;
      if (currentItemId() === id) {
        bar.dataset.wtItem = id;
        bar.dataset.wtParts = String(count());
      }
    });
  }

  function fixHssWatchlistHeader() {
    document.querySelectorAll('.homeSectionsContainer a[href*="id=undefined"]').forEach(function (a) {
      if (a.dataset.wtFixed) return;
      var t = a.querySelector('.sectionTitle');
      if (!t || t.textContent.trim() !== 'Watchlist') return;   /* not our section */
      a.dataset.wtFixed = '1';
      a.removeAttribute('is');        /* stop emby-linkbutton handing it to appRouter */
      a.setAttribute('href', '#/userpluginsettings.html?pageUrl=/WatchTools/pages/watchlist');
      a.addEventListener('click', function (e) {
        e.preventDefault();
        window.location.assign('#/userpluginsettings.html?pageUrl=/WatchTools/pages/watchlist');   /* full document load */
      });
    });
  }

  /* ---------- TV recommendations ---------- */
  /* Jellyfin has "Because you watched ..." rows on the Suggestions tab of movie libraries, not TV libraries.
   * This adds them. For the shows watched last, it asks the server for similar shows (/Items/{id}/Similar)
   * and shows a row for each ("Because you watched X", 3 rows). The same for favorite shows
   * ("Because you like X", 3 rows). Left out: watched shows, favorites, shows in an earlier row, hidden shows.
   * Works on both web layouts (legacy and React). */
  var TV_ROWS = { watched: 3, liked: 3 };   /* rows at most, for each kind */
  var TV_ITEMS = 20;          /* cards per row at most */
  var TV_TRIES = 8;           /* shows to try for each kind (some give no row) */
  var TV_CACHE_MS = 5 * 60 * 1000;
  var tvCache = { key: null, rows: null, at: 0 };
  var tvBusy = false;

  function hashParam(name) {
    var m = new RegExp('[?&]' + name + '=([^&]*)').exec(location.hash);
    return m ? decodeURIComponent(m[1]) : null;
  }

  /* The Suggestions tab of a TV library: { host, parentId }, or null when it is not on screen. */
  function tvSuggestionsHost() {
    var parentId = hashParam('topParentId') || hashParam('parentId');
    /* old page: the tab content has a fixed id and gets "is-active" when it is open */
    var legacy = document.querySelector('#tvRecommendedPage:not(.hide) #suggestionsTab.is-active');
    if (legacy) return { host: legacy, parentId: parentId };
    /* new page: the Suggestions tab is tab=1. Wait until its own rows (or the empty message) are there,
     * so our rows land below them. */
    var page = document.querySelector('#tvshowsPage:not(.hide)');
    if (page && /^#\/tv(\.html)?(\?|$)/.test(location.hash) && hashParam('tab') === '1' &&
        page.querySelector('h2:not(.wt-heading), .noItemsMessage, .card[data-id]')) {
      return { host: page, parentId: parentId };
    }
    return null;
  }

  function shuffle(list) {
    for (var i = list.length - 1; i > 0; i--) {
      var j = Math.floor(Math.random() * (i + 1));
      var t = list[i]; list[i] = list[j]; list[j] = t;
    }
    return list;
  }

  /* Rows: [{ title, items }]. Cached for a few minutes. */
  function loadTvRecs(parentId) {
    var c = client();
    var key = userId() + '|' + (parentId || '');
    if (tvCache.key === key && Date.now() - tvCache.at < TV_CACHE_MS) return Promise.resolve(tvCache.rows);

    /* the episodes watched last, and the favorite shows */
    var plays = { userId: userId(), IncludeItemTypes: 'Episode', Filters: 'IsPlayed', Recursive: true,
      SortBy: 'DatePlayed', SortOrder: 'Descending', Limit: 100, EnableImages: false, EnableUserData: false };
    var favs = { userId: userId(), IncludeItemTypes: 'Series', Filters: 'IsFavorite', Recursive: true,
      EnableImages: false, EnableUserData: false };
    if (parentId) { plays.ParentId = parentId; favs.ParentId = parentId; }

    return Promise.all([c.getJSON(c.getUrl('Items', plays)), c.getJSON(c.getUrl('Items', favs)), sync(false)]).then(function (res) {
      var seen = {};        /* shows watched lately */
      var liked = {};       /* favorite shows */
      var watched = [];
      var likes = [];
      ((res[0] && res[0].Items) || []).forEach(function (ep) {
        if (!ep.SeriesId || seen[ep.SeriesId]) return;
        seen[ep.SeriesId] = true;
        if (hidden[ep.SeriesId] === undefined) watched.push({ id: ep.SeriesId, name: ep.SeriesName || '', kind: 'watched' });
      });
      ((res[1] && res[1].Items) || []).forEach(function (it) {
        liked[it.Id] = true;
        /* a favorite that was also watched lately already has its "watched" row */
        if (hidden[it.Id] === undefined && !seen[it.Id]) likes.push({ id: it.Id, name: it.Name || '', kind: 'liked' });
      });
      var baselines = watched.slice(0, TV_TRIES).concat(shuffle(likes).slice(0, TV_TRIES));

      /* similar shows for each of them */
      return Promise.all(baselines.map(function (b) {
        return c.getJSON(c.getUrl('Items/' + b.id + '/Similar', {
          userId: userId(), limit: 30, Fields: 'PrimaryImageAspectRatio,ProductionYear',
          ImageTypeLimit: 1, EnableImageTypes: 'Primary'
        })).catch(function () { return null; });
      })).then(function (lists) {
        var d = { seen: seen, liked: liked, baselines: baselines, lists: lists, allowed: null };
        if (!parentId) return d;
        /* when one library is open, keep only shows from that library */
        var ids = [];
        lists.forEach(function (r) { ((r && r.Items) || []).forEach(function (it) { ids.push(it.Id); }); });
        return Promise.all(chunks(ids, 50).map(function (part) {
          return c.getJSON(c.getUrl('Items', { userId: userId(), ParentId: parentId, Recursive: true,
            IncludeItemTypes: 'Series', Ids: part.join(','), EnableImages: false, EnableUserData: false }));
        })).then(function (found) {
          d.allowed = {};
          found.forEach(function (r) { ((r && r.Items) || []).forEach(function (it) { d.allowed[it.Id] = true; }); });
          return d;
        });
      });
    }).then(function (d) {
      /* build the rows: "watched" rows first, then "like" rows. A show is in one row only. */
      var used = {};
      var rows = [];
      var count = { watched: 0, liked: 0 };
      d.baselines.forEach(function (b, i) {
        if (count[b.kind] >= TV_ROWS[b.kind]) return;
        var r = d.lists[i];
        var items = ((r && r.Items) || []).filter(function (it) {
          var ud = it.UserData || {};
          return it.Type === 'Series' && !d.seen[it.Id] && !d.liked[it.Id] && !used[it.Id] && hidden[it.Id] === undefined &&
            !ud.Played && ud.UnplayedItemCount !== 0 && (!d.allowed || d.allowed[it.Id]);
        }).slice(0, TV_ITEMS);
        if (!items.length) return;
        items.forEach(function (it) { used[it.Id] = true; });
        count[b.kind]++;
        rows.push({ title: (b.kind === 'liked' ? 'Because you like ' : 'Because you watched ') + b.name, items: items });
      });
      tvCache = { key: key, rows: rows, at: Date.now() };
      return rows;
    });
  }

  /* Left and right buttons for a row, like the native scroller. A button is disabled at its end. */
  function scrollArrows(list) {
    var box = el('div', 'wt-arrows');
    function arrow(icon, label, dir) {
      var btn = el('button', 'wt-arrow');
      btn.type = 'button';
      btn.title = label;
      btn.setAttribute('aria-label', label);
      var ic = el('span', 'material-icons', icon);
      ic.setAttribute('aria-hidden', 'true');
      btn.appendChild(ic);
      btn.addEventListener('click', function () {
        list.scrollBy({ left: dir * list.clientWidth * 0.85, behavior: 'smooth' });
      });
      return btn;
    }
    var prev = arrow('chevron_left', 'Previous', -1);
    var next = arrow('chevron_right', 'Next', 1);
    function update() {
      prev.disabled = list.scrollLeft <= 1;
      next.disabled = list.scrollLeft + list.clientWidth >= list.scrollWidth - 1;
      box.style.visibility = list.scrollWidth > list.clientWidth + 1 ? '' : 'hidden';   /* nothing to scroll */
    }
    list.addEventListener('scroll', update, { passive: true });
    /* The row is rebuilt when the page changes. Stop listening when it has left the page, or listeners pile up. */
    function onResize() {
      if (list.isConnected) update();
      else window.removeEventListener('resize', onResize);
    }
    window.addEventListener('resize', onResize);
    setTimeout(update, 0);
    setTimeout(update, 500);   /* the row has its size only after it is in the page */
    box.appendChild(prev);
    box.appendChild(next);
    return box;
  }

  function buildTvRecs(rows, key) {
    var box = el('div', 'wt-tvrecs');
    box.dataset.key = key;
    rows.forEach(function (row) {
      var section = el('div', 'verticalSection wt-recsection');
      var head = el('div', 'wt-head padded-left padded-right');
      head.appendChild(el('h2', 'sectionTitle sectionTitle-cards', row.title));
      var list = el('div', 'wt-row padded-left padded-right');
      row.items.forEach(function (it) { list.appendChild(makeCard(it, 'overflowPortrait')); });
      head.appendChild(scrollArrows(list));
      section.appendChild(head);
      section.appendChild(list);
      box.appendChild(section);
    });
    return box;
  }

  function addTvRecs() {
    var target = tvSuggestionsHost();
    var old = document.querySelector('.wt-tvrecs');
    if (!target) { if (old) old.remove(); return; }
    var key = userId() + '|' + (target.parentId || '');
    if (old && old.parentNode === target.host && old.dataset.key === key) return;
    if (old) old.remove();
    if (tvBusy) return;
    tvBusy = true;
    loadTvRecs(target.parentId).then(function (rows) {
      var now = tvSuggestionsHost();
      if (!now || now.host !== target.host || !rows.length || document.querySelector('.wt-tvrecs')) return;
      now.host.appendChild(buildTvRecs(rows, key));
      hideCards();
    }).catch(noop).then(function () { tvBusy = false; });
  }

  /* ---------- run when the page changes ---------- */
  function tick() {
    if (!client() || !userId()) return;
    loadConfig().then(runFeatures);
  }

  function runFeatures() {
    var cards = pageCards();   /* once for all the steps below */
    if (features.hidden) {
      addRemoveButtons(cards);
      hideCards(cards);
      sync(false).then(function () { hideCards(); });
    }
    if (features.watchlist) {
      addCardWatchButtons(cards);
      loadWl().then(paintCardWatch);
      fixHssWatchlistHeader();
    }
    addItemPageControls();
    addTvRecs();
  }

  /* Our own changes (buttons, rows, our pages) are DOM changes too. Do not run again for those. */
  function isOurs(node) {
    return node.nodeType === 1 && String(node.className).indexOf('wt-') >= 0;
  }
  function ownMutation(m) {
    if (m.target.closest && m.target.closest('.wt-page-root, .wt-tvrecs')) return true;
    var nodes = Array.prototype.slice.call(m.addedNodes).concat(Array.prototype.slice.call(m.removedNodes));
    return nodes.length > 0 && nodes.every(isOurs);
  }

  var timer;
  new MutationObserver(function (mutations) {
    if (mutations.every(ownMutation)) return;
    clearTimeout(timer);
    timer = setTimeout(tick, 300);
  }).observe(document.body, { childList: true, subtree: true });
})();
