/* BizLedger public business website - Heritage design.
   Content (business name, texts, cars, feed cards, logo) comes from the ERP: GET /Portfolio/Content,
   edited in Admin > Portfolio. js/data.js is only the fallback when that request fails.
   No phone / WhatsApp number or vehicle registration is shown: every button opens a message form that
   posts to /Portfolio/Message, and the owner reads it in Admin > Portfolio > Messages. */
(function () {
  "use strict";
  var D = window.SiteData;
  if (!D) return;
  var reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  var $ = function (s, r) { return (r || document).querySelector(s); };
  var $$ = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
  var esc = function (s) { var d = document.createElement("div"); d.textContent = String(s == null ? "" : s); return d.innerHTML; };
  var clean = function (v) { return typeof v === "string" ? v.trim() : ""; };

  /* ---------- content ---------- */
  function load() {
    return fetch("/Portfolio/Content", { headers: { Accept: "application/json" } })
      .then(function (r) { if (!r.ok) throw new Error("HTTP " + r.status); return r.json(); })
      .then(function (result) {
        var c = result && result.content;
        if (!c || !Array.isArray(c.fleet)) return;
        D.business = Object.assign({}, D.business, c.business || {});
        D.hero = Object.assign({}, D.hero, pick(c.hero));
        D.sections = Object.assign({}, D.sections, pick(c.sections));
        if (c.fleet.length) D.fleet = c.fleet;
        D.feeds = Array.isArray(c.feeds) ? c.feeds : [];
        if (clean(result.logoUrl)) D.logoUrl = result.logoUrl;
      })
      .catch(function (e) { console.warn("Using built-in website content.", e); });
  }
  // keep built-in texts where the saved value is empty
  function pick(obj) { var o = {}; Object.keys(obj || {}).forEach(function (k) { if (obj[k] !== "" && obj[k] != null) o[k] = obj[k]; }); return o; }

  // "SCORPIO CLASSIC SMT 9S" -> "Scorpio Classic SMT 9S" (only when typed all in capitals)
  function niceName(s) {
    s = clean(s);
    if (!s || s !== s.toUpperCase()) return s;
    return s.split(/\s+/).map(function (w) { return /^[A-Z]{4,}$/.test(w) ? w.charAt(0) + w.slice(1).toLowerCase() : w; }).join(" ");
  }
  function niceCategory(s) { s = clean(s); return s.length > 3 ? s.charAt(0) + s.slice(1).toLowerCase() : s.toUpperCase(); }

  function cars() {
    return D.fleet.filter(function (c) { return clean(c.image); }).map(function (c, i) {
      var gallery = [c.image].concat(Array.isArray(c.sideImages) ? c.sideImages : []).filter(function (g) { return clean(g); });
      var seats = clean(String(c.seats || ""));
      var numeric = /^\d+$/.test(seats);
      return {
        id: clean(c.id) || "car-" + (i + 1),
        name: niceName(c.model || c.name),
        category: niceCategory(c.category),
        seats: seats || "-",
        seatsLabel: numeric ? "Seats" : "Capacity",
        use: clean(c.type) || clean(c.useCase),
        note: clean(c.capacityNote),
        tags: (Array.isArray(c.tags) ? c.tags : []).filter(function (t) { return clean(t); }),
        image: c.image,
        gallery: gallery,
        photoCount: gallery.length + (gallery.length === 1 ? " photo" : " photos")
      };
    });
  }
  function feeds() {
    return D.feeds.filter(function (f) { return clean(f.name); }).map(function (f, i) {
      return { id: clean(f.id) || "feed-" + (i + 1), name: f.name, tag: clean(f.tag), pack: clean(f.packSize || f.pack),
        text: clean(f.description || f.text), image: clean(f.image) || "assets/logo-emblem.svg" };
    });
  }

  /* ---------- texts ---------- */
  // "A fleet for every journey" -> "A fleet for <em>every journey</em>"; "Reliable rides. Healthy ponds." -> line break + <em>
  function rich(text) {
    text = clean(text);
    var comma = text.indexOf(",");
    if (comma > 0 && comma < text.length - 2) return esc(text.slice(0, comma + 1)) + "<br><em>" + esc(text.slice(comma + 1).trim()) + "</em>";
    var cut = text.lastIndexOf(" ");
    return cut > 0 ? esc(text.slice(0, cut + 1)) + "<em>" + esc(text.slice(cut + 1)) + "</em>" : esc(text);
  }
  function fillTexts() {
    var B = D.business, H = D.hero, S = D.sections;
    var values = { name: clean(B.name) || "Sunrise Travels & Agro", year: String(new Date().getFullYear()),
      heroText: H.introText, bookButton: H.bookButtonText, fleetText: S.fleetDescription, feedText: S.feedDescription,
      contactTitle: S.contactTitle, contactText: S.contactDescription, footerText: S.footerDescription, address: clean(B.address) };
    $$("[data-bind]").forEach(function (el) { var v = values[el.getAttribute("data-bind")]; if (clean(v)) el.textContent = v; });
    var richValues = { heroTitle: H.title, fleetTitle: S.fleetTitle, feedTitle: S.feedTitle };
    $$("[data-rich]").forEach(function (el) { var v = richValues[el.getAttribute("data-rich")]; if (clean(v)) el.innerHTML = rich(v); });
    $$("[data-address]").forEach(function (el) { el.hidden = !values.address; });
    if (D.logoUrl) $$("[data-logo]").forEach(function (img) { img.src = D.logoUrl; });
    $$("[data-logo]").forEach(function (img) { img.alt = values.name + " logo"; });
    document.title = values.name + " · Car Rental & Fish Feed";
  }

  /* ---------- templates ---------- */
  function fillFields(node, item) {
    $$("[data-f]", node).forEach(function (el) {
      var key = el.getAttribute("data-f"), value = item[key];
      if (el.tagName === "IMG") { el.src = value; el.alt = item.name || ""; el.loading = "lazy"; el.decoding = "async"; return; }
      if (key === "tags") { el.innerHTML = item.tags.map(function (t) { return "<span>" + esc(t) + "</span>"; }).join(""); el.hidden = !item.tags.length; return; }
      if (key === "index") { el.textContent = String(item._i + 1).padStart(2, "0"); return; }
      if (key === "icon") { el.className = "bi " + value; return; }
      if (value == null || value === "") { if (el.tagName === "P") el.hidden = true; return; }
      el.textContent = value;
    });
  }
  function render(container, items, extra) {
    var tpl = $("template", container);
    if (!tpl) return [];
    return items.map(function (item, i) {
      item._i = i;
      var frag = tpl.content.cloneNode(true);
      var root = frag.firstElementChild;
      fillFields(frag, item);
      if (extra) extra(root, item);
      container.appendChild(frag);
      return root;
    });
  }

  var CARS = [], FEEDS = [];
  function renderFleet() {
    $$("[data-fleet]").forEach(function (box) {
      render(box, CARS, function (card, car) {
        card.setAttribute("data-category", car.category);
        $$("[data-book]", card).forEach(function (b) { b.addEventListener("click", function () { openForm("BOOKING", car.id); }); });
        $$("[data-view]", card).forEach(function (b) { b.addEventListener("click", function () { openGallery(car); }); });
      });
    });
    $$("[data-filters]").forEach(function (bar) {
      var cats = ["All"].concat(CARS.map(function (c) { return c.category; }).filter(function (c, i, a) { return c && a.indexOf(c) === i; }));
      if (cats.length < 3) { bar.hidden = true; return; }
      bar.innerHTML = cats.map(function (c, i) {
        return '<button type="button" class="chip' + (i === 0 ? " is-active" : "") + '" data-cat="' + esc(c) + '">' + esc(c) + "</button>";
      }).join("");
      bar.addEventListener("click", function (e) {
        var btn = e.target.closest("[data-cat]"); if (!btn) return;
        $$(".chip", bar).forEach(function (c) { c.classList.toggle("is-active", c === btn); });
        var cat = btn.getAttribute("data-cat");
        $$("[data-fleet] [data-category]").forEach(function (card) {
          card.classList.toggle("is-hidden", !(cat === "All" || card.getAttribute("data-category") === cat));
        });
      });
    });
  }
  function renderFeeds() {
    if (!FEEDS.length) {
      $$("[data-feed-section]").forEach(function (s) { s.hidden = true; });
      $$("[data-feed-link]").forEach(function (a) { a.hidden = true; });
      return;
    }
    $$("[data-feeds]").forEach(function (box) {
      render(box, FEEDS, function (card, f) {
        $$("[data-ask]", card).forEach(function (b) { b.addEventListener("click", function () { openForm("FEED", f.id); }); });
      });
    });
  }

  /* ---------- hero slideshow ---------- */
  function slideshow() {
    $$("[data-slideshow]").forEach(function (box) {
      var slides = render(box, CARS, function (s, car) {
        $$("[data-book]", s).forEach(function (b) { b.addEventListener("click", function () { openForm("BOOKING", car.id); }); });
      });
      if (!slides.length) return;
      var dots = $("[data-dots]", box.parentNode);
      var seconds = Math.min(30, Math.max(2, Number(D.hero.slideSeconds) || 4));
      var i = 0, timer = null;
      if (dots) dots.innerHTML = slides.length > 1 ? slides.map(function (_, n) { return '<button type="button" aria-label="Show car ' + (n + 1) + '"></button>'; }).join("") : "";
      function show(n) {
        i = (n + slides.length) % slides.length;
        slides.forEach(function (s, k) { s.classList.toggle("is-active", k === i); });
        if (dots) $$("button", dots).forEach(function (d, k) { d.classList.toggle("is-active", k === i); });
      }
      function stop() { if (timer) clearInterval(timer); timer = null; }
      function start() { stop(); if (!reduceMotion && slides.length > 1) timer = setInterval(function () { show(i + 1); }, seconds * 1000); }
      if (dots) dots.addEventListener("click", function (e) { var b = e.target.closest("button"); if (b) { show($$("button", dots).indexOf(b)); start(); } });
      box.addEventListener("mouseenter", stop); box.addEventListener("mouseleave", start);
      show(0); start();
    });
  }

  /* ---------- message / booking form ---------- */
  var modal, form, mode = "GENERAL";
  var titles = {
    BOOKING: ["Car booking", "Request a vehicle", "Send request"],
    FEED: ["Fish feed", "Ask today's price", "Send question"],
    GENERAL: ["Contact us", "Send us a message", "Send message"]
  };
  function field(name, label, attrs, span) {
    return '<label class="me-field' + (span ? " me-span" : "") + '"><span>' + label + "</span><input name=\"" + name + "\" " + (attrs || "") + "></label>";
  }
  function bodyFor(kind, selectedId) {
    var h = "";
    if (kind === "BOOKING") {
      h += '<label class="me-field me-span"><span>Vehicle</span><select name="subject">' +
        CARS.map(function (c) { return '<option value="' + esc(c.id) + '"' + (c.id === selectedId ? " selected" : "") + ">" + esc(c.name) + " · " + esc(c.seats) + " " + esc(c.seatsLabel.toLowerCase()) + "</option>"; }).join("") +
        '<option value="">Not sure yet - please suggest</option></select></label>';
      h += field("pickup", "Pickup point", 'required maxlength="150" placeholder="Where should we pick you up?"');
      h += field("destination", "Destination", 'required maxlength="150" placeholder="Where are you going?"');
      h += field("travelDate", "Travel date", 'type="date" required');
    } else if (kind === "FEED") {
      h += '<label class="me-field me-span"><span>Fish feed</span><select name="subject">' +
        FEEDS.map(function (f) { return '<option value="' + esc(f.id) + '"' + (f.id === selectedId ? " selected" : "") + ">" + esc(f.name) + (f.pack ? " · " + esc(f.pack) : "") + "</option>"; }).join("") +
        "</select></label>";
    }
    h += field("name", "Your name", 'required maxlength="80" autocomplete="name"');
    h += field("phone", "Mobile number", 'type="tel" required maxlength="20" inputmode="tel" autocomplete="tel" placeholder="10-digit mobile number"');
    var msgLabel = kind === "GENERAL" ? "Message" : "Notes <em>(optional)</em>";
    var msgHint = kind === "BOOKING" ? "Passengers, luggage, return trip..." : kind === "FEED" ? "How many bags? Delivery place?" : "How can we help you?";
    h += '<label class="me-field me-span"><span>' + msgLabel + '</span><textarea name="message" rows="3" maxlength="1000" placeholder="' + msgHint + '"' + (kind === "GENERAL" ? " required" : "") + "></textarea></label>";
    h += '<label class="me-hp" aria-hidden="true">Website <input name="website" tabindex="-1" autocomplete="off"></label>';
    h += '<p class="me-msg me-span" role="status" aria-live="polite"></p>';
    return h;
  }
  function buildModal() {
    modal = document.createElement("div");
    modal.className = "me-modal"; modal.setAttribute("role", "dialog"); modal.setAttribute("aria-modal", "true");
    modal.setAttribute("aria-labelledby", "meFormTitle"); modal.hidden = true;
    modal.innerHTML =
      '<div class="me-modal-backdrop" data-close></div>' +
      '<form class="me-modal-card" novalidate>' +
      '<div class="me-modal-head"><div><span class="me-modal-eyebrow"></span><h2 id="meFormTitle"></h2></div>' +
      '<button type="button" class="me-x" data-close aria-label="Close"><i class="bi bi-x-lg"></i></button></div>' +
      '<div class="me-modal-body"></div>' +
      '<div class="me-modal-foot"><button type="button" class="me-btn-ghost" data-close>Cancel</button>' +
      '<button type="submit" class="me-btn-main"><i class="bi bi-send"></i> <span></span></button></div>' +
      '<div class="me-done" hidden><span class="me-done-ico"><i class="bi bi-check2-circle"></i></span><h2>Thank you!</h2><p></p>' +
      '<button type="button" class="me-btn-main" data-close>Close</button></div></form>';
    document.body.appendChild(modal);
    form = $("form", modal);
    modal.addEventListener("click", function (e) { if (e.target.closest("[data-close]")) closeModal(modal); });
    form.addEventListener("submit", submit);
  }
  function openForm(kind, selectedId) {
    if (!modal) buildModal();
    mode = kind;
    var t = titles[kind];
    $(".me-modal-eyebrow", modal).textContent = t[0];
    $("#meFormTitle", modal).textContent = t[1];
    $(".me-modal-foot .me-btn-main span", modal).textContent = t[2];
    $(".me-modal-body", modal).innerHTML = bodyFor(kind, selectedId);
    $(".me-modal-body", modal).hidden = false; $(".me-modal-foot", modal).hidden = false; $(".me-modal-head", modal).hidden = false;
    $(".me-done", modal).hidden = true;
    var date = form.elements.travelDate;
    if (date) { var d = new Date(); d.setMinutes(d.getMinutes() - d.getTimezoneOffset()); date.min = d.toISOString().slice(0, 10); }
    openModal(modal);
    setTimeout(function () { var f = $("input:not([type=hidden]):not([name=website]), textarea", $(".me-modal-body", modal)); if (f) f.focus(); }, 80);
  }
  window.MEbook = function (id) { openForm("BOOKING", id); };

  function submit(e) {
    e.preventDefault();
    var msg = $(".me-msg", form), btn = $(".me-modal-foot .me-btn-main", form);
    var v = function (n) { var el = form.elements[n]; return el ? el.value.trim() : ""; };
    var need = ["name", "phone"].concat(mode === "BOOKING" ? ["pickup", "destination", "travelDate"] : mode === "GENERAL" ? ["message"] : []);
    var missing = need.filter(function (n) { return !v(n); });
    if (!missing.length && v("phone").replace(/\D/g, "").length < 10) missing.push("phone");
    $$("input, textarea", form).forEach(function (i) { i.classList.toggle("is-invalid", missing.indexOf(i.name) >= 0); });
    if (missing.length) {
      msg.textContent = missing.indexOf("phone") >= 0 && v("phone") ? "Please enter a valid 10-digit mobile number." : "Please fill in the highlighted fields.";
      msg.className = "me-msg me-span is-error"; return;
    }
    var subjectText = "";
    var sel = form.elements.subject;
    if (sel && sel.selectedIndex >= 0 && sel.value) subjectText = sel.options[sel.selectedIndex].text;
    var payload = { topic: mode, subject: subjectText, name: v("name"), phone: v("phone"), pickup: v("pickup"),
      destination: v("destination"), travelDate: v("travelDate"), message: v("message"), website: v("website") };
    btn.disabled = true; msg.textContent = "Sending..."; msg.className = "me-msg me-span";
    fetch("/Portfolio/Message", { method: "POST", headers: { "Content-Type": "application/json", Accept: "application/json" }, body: JSON.stringify(payload) })
      .then(function (r) { return r.json().catch(function () { return {}; }).then(function (j) { return { ok: r.ok, body: j }; }); })
      .then(function (res) {
        if (res.ok && res.body.success) {
          $(".me-modal-body", modal).hidden = true; $(".me-modal-foot", modal).hidden = true; $(".me-modal-head", modal).hidden = true;
          $(".me-done p", modal).textContent = "We have received your " + (mode === "BOOKING" ? "booking request" : mode === "FEED" ? "question" : "message") +
            " and will call you back on " + payload.phone + " soon.";
          $(".me-done", modal).hidden = false;
          return;
        }
        var fe = res.body.fieldErrors || {};
        $$("input, textarea", form).forEach(function (i) { i.classList.toggle("is-invalid", Object.prototype.hasOwnProperty.call(fe, i.name)); });
        msg.textContent = res.body.message || "Your message could not be sent. Please try again.";
        msg.className = "me-msg me-span is-error";
      })
      .catch(function () { msg.textContent = "No internet connection? Please try again."; msg.className = "me-msg me-span is-error"; })
      .then(function () { btn.disabled = false; });
  }

  var lastFocus;
  function openModal(m) { lastFocus = document.activeElement; m.hidden = false; document.body.classList.add("me-lock"); requestAnimationFrame(function () { m.classList.add("is-open"); }); }
  function closeModal(m) { m.classList.remove("is-open"); document.body.classList.remove("me-lock"); setTimeout(function () { m.hidden = true; }, 220); if (lastFocus && lastFocus.focus) lastFocus.focus(); }

  /* ---------- photo gallery ---------- */
  var gallery;
  function openGallery(car) {
    if (!gallery) {
      gallery = document.createElement("div");
      gallery.className = "me-modal me-gallery"; gallery.hidden = true; gallery.setAttribute("role", "dialog"); gallery.setAttribute("aria-modal", "true");
      gallery.innerHTML = '<div class="me-modal-backdrop" data-close></div><div class="me-gallery-card"><button type="button" class="me-x" data-close aria-label="Close"><i class="bi bi-x-lg"></i></button>' +
        '<img class="me-gallery-main" alt=""><div class="me-gallery-info"><div><strong></strong><span></span></div><button type="button" class="me-btn-main" data-gbook><i class="bi bi-calendar-check"></i> Book this car</button></div><div class="me-gallery-thumbs"></div></div>';
      document.body.appendChild(gallery);
      gallery.addEventListener("click", function (e) {
        if (e.target.closest("[data-close]")) closeModal(gallery);
        var t = e.target.closest(".me-gallery-thumbs img");
        if (t) { $(".me-gallery-main", gallery).src = t.src; $$(".me-gallery-thumbs img", gallery).forEach(function (x) { x.classList.toggle("is-active", x === t); }); }
        if (e.target.closest("[data-gbook]")) { closeModal(gallery); setTimeout(function () { openForm("BOOKING", gallery.getAttribute("data-car")); }, 240); }
      });
    }
    gallery.setAttribute("data-car", car.id);
    $(".me-gallery-main", gallery).src = car.gallery[0]; $(".me-gallery-main", gallery).alt = car.name;
    $(".me-gallery-info strong", gallery).textContent = car.name;
    $(".me-gallery-info span", gallery).textContent = [car.seats + " " + car.seatsLabel.toLowerCase(), car.category, car.use].filter(Boolean).join(" · ");
    $(".me-gallery-thumbs", gallery).innerHTML = car.gallery.length > 1 ? car.gallery.map(function (g, i) { return '<img src="' + esc(g) + '" alt="' + esc(car.name) + " photo " + (i + 1) + '"' + (i === 0 ? ' class="is-active"' : "") + ">"; }).join("") : "";
    openModal(gallery);
  }

  /* ---------- page behaviour ---------- */
  function chrome() {
    $$("[data-open-booking]").forEach(function (b) { b.addEventListener("click", function (e) { e.preventDefault(); openForm("BOOKING"); }); });
    $$("[data-open-message]").forEach(function (b) { b.addEventListener("click", function (e) { e.preventDefault(); openForm("GENERAL"); }); });
    var header = $("[data-header]");
    if (header) { var on = function () { header.classList.toggle("is-scrolled", window.scrollY > 12); }; on(); window.addEventListener("scroll", on, { passive: true }); }
    $$("[data-menu-toggle]").forEach(function (t) {
      t.addEventListener("click", function () { var open = !document.body.classList.contains("menu-open"); document.body.classList.toggle("menu-open", open); t.setAttribute("aria-expanded", String(open)); });
    });
    $$("[data-menu] a").forEach(function (a) { a.addEventListener("click", function () { document.body.classList.remove("menu-open"); }); });
    document.addEventListener("keydown", function (e) { if (e.key === "Escape") $$(".me-modal.is-open").forEach(closeModal); });
    var fab = document.createElement("button");
    fab.type = "button"; fab.className = "me-fab"; fab.setAttribute("aria-label", "Send us a message");
    fab.innerHTML = '<i class="bi bi-chat-heart-fill"></i>';
    fab.addEventListener("click", function () { openForm("GENERAL"); });
    document.body.appendChild(fab);
  }
  function reveal() {
    if ("IntersectionObserver" in window && !reduceMotion) {
      var io = new IntersectionObserver(function (entries) { entries.forEach(function (en) { if (en.isIntersecting) { en.target.classList.add("is-in"); io.unobserve(en.target); } }); }, { threshold: 0.12, rootMargin: "0px 0px -40px 0px" });
      $$(".reveal").forEach(function (el) { el.style.transitionDelay = (Number(el.getAttribute("data-delay")) || 0) + "ms"; io.observe(el); });
    } else $$(".reveal").forEach(function (el) { el.classList.add("is-in"); });
  }
  function services() {
    $$("[data-services]").forEach(function (box) { render(box, D.services || []); });
    $$("[data-steps]").forEach(function (box) { render(box, D.steps || []); });
  }

  document.addEventListener("DOMContentLoaded", function () {
    chrome();
    load().then(function () {
      CARS = cars(); FEEDS = feeds();
      fillTexts(); slideshow(); renderFleet(); renderFeeds(); services(); reveal();
    });
  });
})();
