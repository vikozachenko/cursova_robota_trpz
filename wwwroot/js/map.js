/* MOBI map helpers: Leaflet + OpenStreetMap. Дані — з /api/vehicles та /api/zones (MySQL). */
window.Mobi = (function () {
  var KYIV = [50.4501, 30.5234];
  var COLORS = { available: ['#4F6B2A', '#fff'], reserved: ['#C6F135', '#1D2420'], in_use: ['#1D2420', '#fff'], maintenance: ['#D9A441', '#1D2420'], unavailable: ['#B5533C', '#fff'] };
  var ZONE = {
    permitted: { color: '#7E9444', fillColor: '#C6D58A', fillOpacity: .28, weight: 2, dashArray: '6 5' },
    parking: { color: '#3E5420', fillColor: '#4F6B2A', fillOpacity: .45, weight: 2 },
    restricted: { color: '#B5533C', fillColor: '#B5533C', fillOpacity: .25, weight: 2, dashArray: '4 4' }
  };

  function esc(s) { return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); }
  function letter(t) { return t === 'Електросамокат' ? 'С' : t === 'Електровелосипед' ? 'Е' : 'В'; }

  function icon(v, selected) {
    var c = COLORS[v.status] || COLORS.available;
    return L.divIcon({
      className: '',
      html: '<div class="mk' + (selected ? ' mk-sel' : '') + '" style="background:' + c[0] + ';color:' + c[1] + '">' + letter(v.type) + '</div>',
      iconSize: [30, 30], iconAnchor: [15, 15]
    });
  }

  function createMap(el) {
    var map = L.map(el, { scrollWheelZoom: false }).setView(KYIV, 13);
    map.on('click focus', function () { map.scrollWheelZoom.enable(); });
    map.on('mouseout', function () { map.scrollWheelZoom.disable(); });
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; учасники <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>' }).addTo(map);
    return map;
  }

  function loadZones(map) {
    return fetch('/api/zones').then(function (r) { return r.json(); }).then(function (zones) {
      var layers = [];
      zones.forEach(function (z) {
        if (!z.ring || z.ring.length < 3) return;
        var st = Object.assign({}, ZONE[z.type] || ZONE.permitted);
        if (z.status !== 'active') { st.fillOpacity = .08; st.dashArray = '2 6'; }
        var poly = L.polygon(z.ring, st).addTo(map).bindTooltip(esc(z.name) + ' · ' + esc(z.typeLabel) + (z.status !== 'active' ? ' (неактивна)' : ''), { sticky: true });
        layers.push(poly);
      });
      return zones;
    });
  }

  /* Карта транспорту: opts = {el, url, onSelect(v), selectedId} */
  function vehicleMap(opts) {
    var map = createMap(opts.el);
    var markers = {}, data = [], typeFilter = null, selectedId = opts.selectedId || null;
    loadZones(map);

    function render() {
      Object.keys(markers).forEach(function (k) { map.removeLayer(markers[k]); delete markers[k]; });
      data.filter(function (v) { return !typeFilter || String(v.typeId) === String(typeFilter); }).forEach(function (v) {
        var m = L.marker([v.lat, v.lon], { icon: icon(v, v.id === selectedId), title: v.reg }).addTo(map);
        m.on('click', function () { select(v.id, false); });
        markers[v.id] = m;
      });
    }
    function select(id, pan) {
      selectedId = id; render();
      var v = data.filter(function (x) { return x.id === id; })[0];
      if (v && pan) map.setView([v.lat, v.lon], 17);
      if (v && opts.onSelect) opts.onSelect(v);
    }
    function load() {
      return fetch(opts.url).then(function (r) { return r.ok ? r.json() : []; }).then(function (rows) {
        data = rows; render();
        if (rows.length) {
          var pts = rows.map(function (v) { return [v.lat, v.lon]; });
          if (!opts.noFit) map.fitBounds(pts, { padding: [40, 40], maxZoom: 15 });
          if (selectedId) select(selectedId, true); else if (opts.autoSelect) select(rows[0].id, false);
        }
      });
    }
    load();
    return { map: map, select: select, reload: load, setType: function (t) { typeFilter = t || null; render(); } };
  }

  function inRing(ring, lat, lon) {
    var inside = false;
    for (var i = 0, j = ring.length - 1; i < ring.length; j = i++) {
      var yi = ring[i][0], xi = ring[i][1], yj = ring[j][0], xj = ring[j][1];
      if ((yi > lat) !== (yj > lat) && lon < (xj - xi) * (lat - yi) / (yj - yi) + xi) inside = !inside;
    }
    return inside;
  }

  /* Вибір місця завершення поїздки (демо-імітація GPS): opts = {el, start:[lat,lon], onPick(lat,lon,info), shortcuts: el} */
  function picker(opts) {
    var map = createMap(opts.el);
    var marker = null, zones = [];
    map.setView(opts.start || KYIV, 16);
    L.circleMarker(opts.start || KYIV, { radius: 7, color: '#1D2420', fillColor: '#C6F135', fillOpacity: 1, weight: 3 }).addTo(map).bindTooltip('Поточне розташування транспорту');

    function evaluate(lat, lon) {
      var inside = zones.filter(function (z) { return z.status === 'active' && inRing(z.ring, lat, lon); });
      if (inside.some(function (z) { return z.type === 'restricted'; })) return { ok: false, text: 'Обмежена зона — тут завершити поїздку не можна.' };
      var p = inside.filter(function (z) { return z.type === 'parking'; })[0];
      return p ? { ok: true, text: 'Зона паркування: ' + p.name } : { ok: false, text: 'Це не зона паркування — оберіть темно-зелену зону.' };
    }
    function pick(lat, lon) {
      if (!marker) {
        marker = L.marker([lat, lon], { draggable: true }).addTo(map);
        marker.on('dragend', function () { var p = marker.getLatLng(); pick(p.lat, p.lng); });
      } else marker.setLatLng([lat, lon]);
      if (opts.onPick) opts.onPick(lat, lon, evaluate(lat, lon));
    }
    map.on('click', function (e) { pick(e.latlng.lat, e.latlng.lng); });
    loadZones(map).then(function (z) {
      zones = z;
      if (opts.shortcuts) {
        z.filter(function (x) { return x.type === 'parking' && x.status === 'active'; }).forEach(function (x) {
          var b = document.createElement('button');
          b.type = 'button'; b.className = 'btn btn-outline btn-sm'; b.textContent = 'Паркування: ' + x.name;
          b.addEventListener('click', function () { map.setView(x.center, 17); pick(x.center[0], x.center[1]); });
          opts.shortcuts.appendChild(b);
        });
      }
    });
    return { map: map, pick: pick };
  }

  /* Карта зон (адмін): без транспорту, з вибором прямокутника */
  function zonesMap(opts) {
    var map = createMap(opts.el);
    loadZones(map).then(function (zs) {
      var pts = [];
      zs.forEach(function (z) { (z.ring || []).forEach(function (p) { pts.push(p); }); });
      if (pts.length) map.fitBounds(pts, { padding: [30, 30] });
    });
    return map;
  }

  /* Один маркер транспорту (сторінка деталей) */
  function marker(map, pos, status, type) {
    return L.marker(pos, { icon: icon({ status: status, type: type }, true) }).addTo(map);
  }

  /* Заповнює бічну панель (partial _VehiclePanel) даними обраного транспорту і підсвічує його картку у списку */
  function showVehicle(v) {
    var $ = function (id) { return document.getElementById(id); };
    if (!$('panelBody')) return;
    $('panelEmpty').classList.add('hide'); $('panelBody').classList.remove('hide');
    $('pReg').textContent = v.reg; $('pType').textContent = v.type;
    $('pStatus').textContent = v.bookable === false && v.status === 'available' ? 'Недоступний для старту' : v.statusLabel;
    if ($('pNote')) { $('pNote').textContent = v.note || ''; $('pNote').classList.toggle('hide', !v.note); }
    $('pBatt').textContent = v.battery == null ? 'немає' : v.battery + '%';
    $('pBar').style.width = (v.battery == null ? 0 : v.battery) + '%';
    $('pCond').textContent = v.conditionLabel; $('pUpd').textContent = v.updated;
    $('pLink').href = '/Vehicle/Details/' + v.id;
    document.querySelectorAll('.vcard.picked').forEach(function (c) { c.classList.remove('picked'); });
    var card = document.querySelector('.vcard[data-id="' + v.id + '"]');
    if (card) card.classList.add('picked');
  }

  return { showVehicle: showVehicle, marker: marker, vehicleMap: vehicleMap, picker: picker, zonesMap: zonesMap, esc: esc, letter: letter, createMap: createMap, loadZones: loadZones, KYIV: KYIV };
})();
