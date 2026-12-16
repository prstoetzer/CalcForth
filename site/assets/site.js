/* CalcForth's website: light or dark, the menu on a phone, the keys (as
   the key bar at the bottom says), the search box, and the home page's
   screen, which types a few lines of Forth as CalcForth answered them. */
(function () {
  'use strict';
  var doc = document.documentElement;
  var root = doc.getAttribute('data-root') || '';

  function store(k, v) { try { if (v === undefined) return localStorage.getItem(k); localStorage.setItem(k, v); } catch (e) { return null; } }
  function typing(el) {
    el = el || document.activeElement;
    return el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.tagName === 'SELECT' || el.isContentEditable);
  }

  /* ---- light or dark */
  function dark() {
    var t = doc.getAttribute('data-theme');
    if (t) return t === 'dark';
    return window.matchMedia && matchMedia('(prefers-color-scheme: dark)').matches;
  }
  function flip() {
    var t = dark() ? 'light' : 'dark';
    doc.setAttribute('data-theme', t);
    store('calcforth-theme', t);
  }
  var themeButton = document.querySelector('button.theme');
  if (themeButton) themeButton.addEventListener('click', flip);

  /* ---- the menu on a phone, and the side menus closed there */
  var menu = document.querySelector('button.menu'), nav = document.getElementById('nav');
  if (menu && nav) {
    menu.addEventListener('click', function () {
      var open = menu.getAttribute('aria-expanded') !== 'true';
      menu.setAttribute('aria-expanded', open ? 'true' : 'false');
      if (open) nav.setAttribute('data-open', ''); else nav.removeAttribute('data-open');
    });
  }
  if (window.matchMedia && matchMedia('(max-width: 61.99em)').matches) {
    document.querySelectorAll('nav.side details, nav.toc details').forEach(function (d) { d.removeAttribute('open'); });
  } else if (window.matchMedia && matchMedia('(max-width: 83.99em)').matches) {
    document.querySelectorAll('nav.toc details').forEach(function (d) { d.removeAttribute('open'); });
  }
  var current = document.querySelector('nav.side a[aria-current]');
  if (current && current.scrollIntoView && window.matchMedia && matchMedia('(min-width: 62em)').matches) {
    var side = document.querySelector('nav.side');
    if (side && current.offsetTop > side.clientHeight - 40) side.scrollTop = current.offsetTop - side.clientHeight / 3;
  }

  /* ---- the search box */
  var input = document.getElementById('q'), box = document.getElementById('results');
  var index = null, loading = null, picked = -1, shown = [];

  function load() {
    if (index || loading) return loading;
    loading = fetch(root + 'search.json').then(function (r) { return r.json(); }).then(function (list) {
      index = list.map(function (e) {
        e.tl = (e.w || e.t || '').toLowerCase();
        e.xl = (e.x || '').toLowerCase();
        return e;
      });
    }).catch(function () { index = []; });
    return loading;
  }

  function escHtml(s) {
    return String(s).replace(/[&<>"]/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]; });
  }
  function marked(text, terms) {
    var out = escHtml(text);
    terms.forEach(function (t) {
      if (t.length < 2) return;
      var re = new RegExp('(' + escHtml(t).replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + ')', 'gi');
      out = out.replace(re, '<mark>$1</mark>');
    });
    return out;
  }
  function snippet(e, terms) {
    var x = e.x || '';
    if (!x) return '';
    var at = -1;
    for (var i = 0; i < terms.length && at < 0; i++) at = e.xl.indexOf(terms[i]);
    var from = Math.max(0, at - 50);
    var s = x.slice(from, from + 150);
    return (from > 0 ? '... ' : '') + s + (from + 150 < x.length ? ' ...' : '');
  }
  function score(e, q, terms) {
    var s = 0, t = e.tl;
    if (e.w) {
      if (t === q) s += 1000; else if (t.indexOf(q) === 0) s += 420; else if (t.indexOf(q) >= 0) s += 160;
    } else {
      if (t === q) s += 700; else if (t.indexOf(q) === 0) s += 320; else if (t.indexOf(q) >= 0) s += 220;
    }
    for (var i = 0; i < terms.length; i++) {
      var term = terms[i], inT = t.indexOf(term) >= 0, inX = e.xl.indexOf(term) >= 0;
      if (!inT && !inX) return 0;
      s += inT ? 40 : 8;
    }
    if (!e.w && e.u.indexOf('#') < 0) s += 5;
    return s;
  }
  function find(q) {
    q = q.trim().toLowerCase();
    if (!q) return [];
    var terms = q.split(/\s+/);
    var hits = [];
    index.forEach(function (e) { var s = score(e, q, terms); if (s > 0) hits.push([s, e]); });
    hits.sort(function (a, b) { return b[0] - a[0]; });
    return hits.slice(0, 14).map(function (h) { return h[1]; });
  }
  function show(list, q) {
    var terms = q.trim().toLowerCase().split(/\s+/);
    shown = list;
    picked = list.length ? 0 : -1;
    if (!q.trim()) { close(); return; }
    if (!list.length) {
      box.innerHTML = '<p class="none">Nothing on the site has &ldquo;' + escHtml(q.trim()) + '&rdquo;.</p>';
    } else {
      box.innerHTML = list.map(function (e, i) {
        var title = e.w ? '<code>' + escHtml(e.w) + '</code> <span class="stackfx">' + escHtml(e.s || '') + '</span>'
          : marked(e.t, terms);
        return '<a role="option" id="r' + i + '" href="' + escHtml(root + e.u) + '"' + (i === 0 ? ' aria-selected="true"' : '') + '>' +
          '<span class="t">' + title + '</span><span class="p">' + escHtml(e.p) + '</span>' +
          '<span class="x">' + marked(snippet(e, terms), terms) + '</span></a>';
      }).join('');
    }
    box.hidden = false;
    input.setAttribute('aria-expanded', 'true');
  }
  function close() {
    if (!box) return;
    box.hidden = true;
    box.innerHTML = '';
    input.setAttribute('aria-expanded', 'false');
    picked = -1;
  }
  function pick(n) {
    var links = box.querySelectorAll('a');
    if (!links.length) return;
    picked = (n + links.length) % links.length;
    links.forEach(function (a, i) { a.setAttribute('aria-selected', i === picked ? 'true' : 'false'); });
    links[picked].scrollIntoView({ block: 'nearest' });
    input.setAttribute('aria-activedescendant', 'r' + picked);
  }
  if (input && box) {
    var timer = null;
    input.addEventListener('focus', load);
    input.addEventListener('input', function () {
      clearTimeout(timer);
      timer = setTimeout(function () {
        var q = input.value;
        (load() || Promise.resolve()).then(function () { if (index) show(find(q), q); });
      }, 60);
    });
    input.addEventListener('keydown', function (ev) {
      if (ev.key === 'ArrowDown') { ev.preventDefault(); pick(picked + 1); }
      else if (ev.key === 'ArrowUp') { ev.preventDefault(); pick(picked - 1); }
      else if (ev.key === 'Enter') {
        var links = box.querySelectorAll('a');
        if (links.length) { ev.preventDefault(); location.href = links[Math.max(0, picked)].href; }
      } else if (ev.key === 'Escape') { close(); input.blur(); }
    });
    document.addEventListener('click', function (ev) { if (!ev.target.closest('.search')) close(); });
  }

  /* ---- the keys */
  document.addEventListener('keydown', function (ev) {
    if (ev.altKey || ev.ctrlKey || ev.metaKey || typing(ev.target)) return;
    if (ev.key === '/') { if (input) { ev.preventDefault(); input.focus(); input.select(); } return; }
    if (ev.key === 't' || ev.key === 'T') { flip(); return; }
    if (ev.shiftKey) return;
    if (ev.key === 'ArrowLeft' || ev.key === 'ArrowRight') {
      var el = ev.target;
      while (el && el !== document.body) {          /* something that scrolls sideways keeps its arrows */
        if (el.scrollWidth > el.clientWidth + 2 && getComputedStyle(el).overflowX !== 'visible') return;
        el = el.parentElement;
      }
      var a = document.querySelector(ev.key === 'ArrowLeft' ? '.keybar a[rel="prev"]' : '.keybar a[rel="next"]');
      if (a) location.href = a.href;
    }
  });

  /* ---- the home page's screen */
  var live = document.querySelector('.screen-live');
  if (live && window.fetch) {
    var still = live.querySelector('img.still');
    var replay = document.querySelector('button.replay');
    var reduce = window.matchMedia && matchMedia('(prefers-reduced-motion: reduce)').matches;
    var sheet = new Image();
    var info = null, run = 0;
    var canvas = document.createElement('canvas');
    var ctx = canvas.getContext('2d');

    var wait = function (ms, id) {
      return new Promise(function (ok, no) { setTimeout(function () { (id === run ? ok : no)(); }, ms); });
    };
    var frame = function (i) { ctx.drawImage(sheet, 0, i * info.h, info.w, info.h, 0, 0, info.w, info.h); };
    var cell = function (i, x, y) { ctx.drawImage(sheet, x, i * info.h + y, info.cell[0], info.cell[1], x, y, info.cell[0], info.cell[1]); };
    var cursor = function (x, y, on) {
      ctx.fillStyle = on ? '#fff' : '#000';
      ctx.fillRect(x, y, info.cell[0], info.cell[1]);
    };
    var blink = function (x, y, ms, id) {
      var p = Promise.resolve(), n = Math.max(1, Math.round(ms / 260));
      for (var i = 0; i < n; i++) {
        (function (on) { p = p.then(function () { cursor(x, y, on); return wait(260, id); }); })(i % 2 === 0);
      }
      return p;
    };
    var play = function () {
      var id = ++run;
      if (replay) replay.hidden = true;
      frame(0);
      var p = wait(700, id);
      info.steps.forEach(function (st, s) {
        p = p.then(function () { return blink(st.x, st.y, 780, id); });
        for (var k = 0; k < st.n; k++) {
          (function (k) {
            p = p.then(function () {
              cell(s + 1, st.x + k * info.cell[0], st.y);
              if (st.x + (k + 1) * info.cell[0] < info.w) cursor(st.x + (k + 1) * info.cell[0], st.y, true);
              return wait(38 + Math.random() * 62, id);
            });
          })(k);
        }
        p = p.then(function () { return wait(320, id); }).then(function () { frame(s + 1); return wait(650, id); });
      });
      p.then(function () { if (replay) replay.hidden = false; }).catch(function () {});
    };

    fetch(live.getAttribute('data-steps').replace(/^/, root)).then(function (r) { return r.json(); }).then(function (j) {
      info = j;
      sheet.onload = function () {
        canvas.width = info.w;
        canvas.height = info.h;
        canvas.setAttribute('role', 'img');
        canvas.setAttribute('aria-label', still ? still.alt : '');
        if (reduce) return;
        frame(info.steps.length);
        live.replaceChild(canvas, still);
        if ('IntersectionObserver' in window) {
          var seen = new IntersectionObserver(function (es) {
            if (es[0].isIntersecting) { seen.disconnect(); play(); }
          }, { threshold: 0.4 });
          seen.observe(live);
        } else play();
      };
      sheet.src = root + live.getAttribute('data-sheet');
    }).catch(function () {});
    if (replay) replay.addEventListener('click', function () { if (info) play(); });
  }
})();
