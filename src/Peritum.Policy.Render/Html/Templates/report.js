(function () {
  var root = document.documentElement;
  var theme = document.getElementById("theme");
  function darkNow() {
    var set = root.getAttribute("data-theme");
    if (set === "dark") return true;
    if (set === "light") return false;
    return window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches;
  }
  function paintTheme() {
    if (!theme) return;
    theme.textContent = darkNow() ? "Light theme" : "Dark theme";
  }
  paintTheme();
  if (theme) {
    theme.addEventListener("click", function () {
      root.setAttribute("data-theme", darkNow() ? "light" : "dark");
      paintTheme();
    });
  }

  var links = document.querySelectorAll("nav a[href^='#']");
  function mark() {
    var id = (location.hash || "#overview").slice(1);
    links.forEach(function (link) {
      var on = link.getAttribute("href") === "#" + id;
      link.classList.toggle("on", on);
    });
  }
  window.addEventListener("hashchange", mark);
  mark();

  document.querySelectorAll(".why").forEach(function (button) {
    button.addEventListener("click", function () {
      var target = document.getElementById(button.getAttribute("data-t"));
      if (target) target.hidden = !target.hidden;
    });
  });

  var search = document.getElementById("search");
  var fw = document.getElementById("flt-fw");
  var dom = document.getElementById("flt-dom");
  var st = document.getElementById("flt-st");
  var time = document.getElementById("flt-time");

  function needle() {
    return search && search.value ? search.value.trim().toLowerCase() : "";
  }
  function matches(el, text) {
    if (!text) return true;
    return (el.getAttribute("data-search") || "").toLowerCase().indexOf(text) >= 0;
  }
  function applyFilters() {
    var text = needle();
    document.querySelectorAll("[data-search]").forEach(function (el) {
      if (el.closest("#controls") || el.closest("#obligations")) return;
      el.hidden = !matches(el, text);
    });
    document.querySelectorAll("#controls tbody tr").forEach(function (row) {
      var frameworks = (row.getAttribute("data-fw") || "").split(" ");
      var okFw = !fw || fw.value === "" || frameworks.indexOf(fw.value) >= 0;
      var okDom = !dom || dom.value === "" || row.getAttribute("data-domain") === dom.value;
      var okSt = !st || st.value === "" || row.getAttribute("data-status") === st.value;
      row.hidden = !(okFw && okDom && okSt && matches(row, text));
    });
    document.querySelectorAll("#obligations tbody tr").forEach(function (row) {
      var okTime = !time || time.value === "" || row.getAttribute("data-temporal") === time.value;
      row.hidden = !(okTime && matches(row, text));
    });
  }
  [search, fw, dom, st, time].forEach(function (el) {
    if (!el) return;
    el.addEventListener("input", applyFilters);
    el.addEventListener("change", applyFilters);
  });

  document.querySelectorAll(".heat-cell").forEach(function (cell) {
    cell.addEventListener("click", function () {
      var map = cell.getAttribute("data-map");
      var key = cell.getAttribute("data-l") + "x" + cell.getAttribute("data-i");
      document.querySelectorAll("#risks tbody tr").forEach(function (row) {
        row.hidden = row.getAttribute("data-" + map) !== key;
      });
    });
  });

  var dataEl = document.getElementById("crosswalk-data");
  if (!dataEl) return;
  var rows = JSON.parse(dataEl.textContent || "[]");
  var byControl = {};
  rows.forEach(function (row) {
    (row.controls || []).forEach(function (control) {
      if (!byControl[control]) byControl[control] = [];
      byControl[control].push(row);
    });
  });
  var q = document.getElementById("xw-q");
  var list = document.getElementById("xw-req");
  var controls = document.getElementById("xw-controls");
  var others = document.getElementById("xw-others");
  function showRequirements() {
    if (!list) return;
    var text = q && q.value ? q.value.trim().toLowerCase() : "";
    list.innerHTML = "";
    var shown = 0;
    for (var i = 0; i < rows.length; i++) {
      var row = rows[i];
      var hay = (row.requirement_id + " " + row.title + " " + row.framework_id).toLowerCase();
      if (text && hay.indexOf(text) < 0) continue;
      shown++;
      if (shown > 40) break;
      var button = document.createElement("button");
      button.type = "button";
      button.className = "btn";
      button.textContent = row.requirement_id;
      button.setAttribute("data-id", row.requirement_id);
      button.addEventListener("click", function (event) {
        openRequirement(event.currentTarget.getAttribute("data-id"));
      });
      list.appendChild(button);
    }
  }
  function openRequirement(id) {
    var row = null;
    for (var i = 0; i < rows.length; i++) {
      if (rows[i].requirement_id === id) { row = rows[i]; break; }
    }
    if (!row || !controls || !others) return;
    controls.innerHTML = "";
    others.innerHTML = "";
    var seen = {};
    (row.controls || []).forEach(function (control) {
      var item = document.createElement("div");
      item.className = "mono";
      item.textContent = control;
      controls.appendChild(item);
      (byControl[control] || []).forEach(function (other) {
        if (other.requirement_id === row.requirement_id) return;
        if (other.framework_id === row.framework_id) return;
        if (seen[other.requirement_id]) return;
        seen[other.requirement_id] = true;
        var line = document.createElement("div");
        line.textContent = other.requirement_id + " — " + (other.title || "");
        others.appendChild(line);
      });
    });
  }
  if (q) q.addEventListener("input", showRequirements);
  showRequirements();
})();
