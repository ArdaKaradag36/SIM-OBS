const $ = (id) => document.getElementById(id);

function apiUrl(path) {
  const raw = document.querySelector('meta[name="obs-api-base"]')?.getAttribute("content");
  const base = raw != null ? String(raw).trim().replace(/\/$/, "") : "";
  const p = path.startsWith("/") ? path : `/${path}`;
  return base ? `${base}${p}` : p;
}

async function getJson(path) {
  const res = await fetch(apiUrl(path));
  const text = await res.text();
  let data;
  try {
    data = JSON.parse(text);
  } catch {
    const t = text.trimStart();
    if (t.startsWith("<!") || t.includes("<!DOCTYPE")) {
      throw new Error(
        "API yanıtı beklenenden farklı. Uygulamayı `dotnet run` ile aynı kökten açın veya meta obs-api-base ile API adresini tanımlayın."
      );
    }
    throw new Error(`Geçersiz yanıt (${res.status})`);
  }
  if (!res.ok) {
    throw new Error(data.error || data.mesaj || data.title || `HTTP ${res.status}`);
  }
  return data;
}

function parseLong(s) {
  const t = String(s).trim();
  if (!t) return null;
  const n = Number(t);
  if (!Number.isFinite(n) || !Number.isInteger(n)) return null;
  return n;
}

function renderPager(el, { total, page, pageSize, onPage }) {
  if (!el) return;
  const pages = Math.max(1, Math.ceil(Number(total) / pageSize));
  const p = Math.min(page, pages);
  el.innerHTML = "";
  const info = document.createElement("span");
  info.textContent = `${total.toLocaleString("tr-TR")} kayıt · ${p} / ${pages}`;
  el.appendChild(info);

  const prev = document.createElement("button");
  prev.type = "button";
  prev.textContent = "Önceki";
  prev.disabled = p <= 1;
  prev.addEventListener("click", () => onPage(p - 1));
  el.appendChild(prev);

  const next = document.createElement("button");
  next.type = "button";
  next.textContent = "Sonraki";
  next.disabled = p >= pages;
  next.addEventListener("click", () => onPage(p + 1));
  el.appendChild(next);
}

const viewMeta = {
  genel: { title: "Özet", lede: "Kayıt sayıları" },
  ogrenciler: { title: "Öğrenciler", lede: "Liste ve arama" },
  ders: { title: "Ders kayıtları", lede: "Tüm kayıtlar" },
  notlar: { title: "Notlar", lede: "Tüm notlar" },
  devamsizlik: { title: "Devamsızlık", lede: "Tüm kayıtlar" },
  loglar: { title: "İşlem logları", lede: "Sistem kayıtları" },
  senkron: { title: "Öğrenci numarası", lede: "İlişkili tablolarla birlikte güncelleme" },
};

function showView(name) {
  document.querySelectorAll(".view").forEach((v) => {
    v.hidden = true;
  });
  const el = $(`view-${name}`);
  if (el) el.hidden = false;

  document.querySelectorAll(".nav-item").forEach((b) => {
    const on = b.dataset.view === name;
    b.classList.toggle("is-active", on);
    if (on) b.setAttribute("aria-current", "page");
    else b.removeAttribute("aria-current");
  });

  const meta = viewMeta[name];
  if (meta) {
    $("pageTitle").textContent = meta.title;
    $("pageLede").textContent = meta.lede;
  }

  if (name === "genel") loadOzet();
  if (name === "ogrenciler") loadOgrenciler(state.ogrPage, state.ogrQ);
  if (name === "ders") loadDersGlobal(state.dersPage);
  if (name === "notlar") loadNotGlobal(state.notPage);
  if (name === "devamsizlik") loadDevGlobal(state.devPage);
  if (name === "loglar") loadLogs(state.logPage);
}

const state = {
  ogrPage: 1,
  ogrQ: "",
  ogrDetayNo: null,
  ogrDetaySub: "ders",
  ogrDetayPage: 1,
  dersPage: 1,
  notPage: 1,
  devPage: 1,
  logPage: 1,
  sayfaBoyutu: 25,
};

document.querySelectorAll(".nav-item").forEach((btn) => {
  btn.addEventListener("click", () => showView(btn.dataset.view));
});

function statSkeleton() {
  const box = $("ozetStats");
  box.className = "stats stats--skeleton";
  box.innerHTML = Array(5)
    .fill(0)
    .map(() => '<div class="skeleton skeleton--card"></div>')
    .join("");
}

async function loadOzet() {
  const box = $("ozetStats");
  statSkeleton();
  try {
    const o = await getJson("/api/obs/ozet");
    const items = [
      ["Öğrenci", o.ogrenciSayisi],
      ["Ders kaydı", o.dersKayitSayisi],
      ["Not", o.notSayisi],
      ["Devamsızlık", o.devamsizlikSayisi],
      ["Log", o.logSayisi],
    ];
    box.className = "stats";
    box.innerHTML = "";
    items.forEach(([label, val]) => {
      const d = document.createElement("div");
      d.className = "stat-card";
      d.innerHTML = `<div class="stat-card__label">${label}</div><div class="stat-card__value">${Number(val).toLocaleString("tr-TR")}</div>`;
      box.appendChild(d);
    });
  } catch (e) {
    box.className = "stats";
    box.innerHTML = `<p class="alert alert--error">${escapeHtml(e.message)}</p>`;
  }
}

function bindOgrenciler() {
  $("ogrAraBtn").addEventListener("click", () => {
    state.ogrQ = $("ogrAra").value.trim();
    state.ogrPage = 1;
    loadOgrenciler(1, state.ogrQ);
  });
  $("ogrAra").addEventListener("keydown", (ev) => {
    if (ev.key === "Enter") $("ogrAraBtn").click();
  });
  $("ogrDetayKapat").addEventListener("click", () => {
    state.ogrDetayNo = null;
    $("ogrDetay").hidden = true;
    document.querySelectorAll("#ogrTbody tr").forEach((tr) => tr.classList.remove("is-selected"));
  });
  document.querySelectorAll("#ogrSubtabs .tabs__btn").forEach((btn) => {
    btn.addEventListener("click", () => {
      document.querySelectorAll("#ogrSubtabs .tabs__btn").forEach((b) => b.classList.remove("is-active"));
      btn.classList.add("is-active");
      state.ogrDetaySub = btn.dataset.sub;
      state.ogrDetayPage = 1;
      loadOgrenciDetayTab();
    });
  });
}

async function loadOgrenciler(page, q) {
  const tbody = $("ogrTbody");
  tbody.innerHTML = '<tr><td colspan="4" class="muted">Yükleniyor…</td></tr>';
  const params = new URLSearchParams({ sayfa: String(page), sayfaBoyutu: String(state.sayfaBoyutu) });
  if (q) params.set("q", q);
  try {
    const data = await getJson(`/api/obs/ogrenciler?${params}`);
    tbody.innerHTML = "";
    const rows = data.kayitlar || [];
    if (rows.length === 0) {
      tbody.innerHTML = '<tr><td colspan="4">Kayıt yok.</td></tr>';
    } else {
      rows.forEach((r) => {
        const tr = document.createElement("tr");
        tr.className = "clickable";
        if (state.ogrDetayNo === r.ogrenciNo) tr.classList.add("is-selected");
        tr.innerHTML = `<td>${r.ogrenciNo}</td><td>${r.tckn}</td><td>${escapeHtml(r.ad)}</td><td>${escapeHtml(r.soyad)}</td>`;
        tr.addEventListener("click", () => openOgrenciDetay(r.ogrenciNo));
        tbody.appendChild(tr);
      });
    }
    state.ogrPage = data.sayfa;
    renderPager($("ogrPager"), {
      total: data.toplam,
      page: data.sayfa,
      pageSize: data.sayfaBoyutu,
      onPage: (np) => loadOgrenciler(np, q),
    });
  } catch (e) {
    tbody.innerHTML = `<tr><td colspan="4" class="alert alert--error">${escapeHtml(e.message)}</td></tr>`;
  }
}

function escapeHtml(s) {
  const d = document.createElement("div");
  d.textContent = s;
  return d.innerHTML;
}

async function openOgrenciDetay(ogrenciNo) {
  state.ogrDetayNo = ogrenciNo;
  state.ogrDetayPage = 1;
  $("ogrDetay").hidden = false;
  document.querySelectorAll("#ogrTbody tr").forEach((tr) => {
    tr.classList.toggle("is-selected", tr.cells[0]?.textContent === String(ogrenciNo));
  });
  try {
    const p = await getJson(`/api/obs/ogrenciler/${ogrenciNo}/profil`);
    $("ogrDetayBaslik").textContent = `${p.ad} ${p.soyad}`;
    $("ogrDetayMeta").innerHTML = `
      <dt>Öğrenci no</dt><dd>${p.ogrenciNo}</dd>
      <dt>TCKN</dt><dd>${p.tckn}</dd>
      <dt>Ders kayıt</dt><dd>${p.dersKayitSayisi}</dd>
      <dt>Not</dt><dd>${p.notSayisi}</dd>
      <dt>Devamsızlık</dt><dd>${p.devamsizlikSayisi}</dd>`;
    loadOgrenciDetayTab();
  } catch (e) {
    $("ogrDetayMeta").innerHTML = `<p class="alert alert--error">${escapeHtml(e.message)}</p>`;
  }
}

async function loadOgrenciDetayTab() {
  const no = state.ogrDetayNo;
  if (no == null) return;
  const thead = $("ogrDetayThead");
  const tbody = $("ogrDetayTbody");
  const sub = state.ogrDetaySub;
  const page = state.ogrDetayPage;
  const ps = new URLSearchParams({ sayfa: String(page), sayfaBoyutu: String(state.sayfaBoyutu) });
  tbody.innerHTML = '<tr><td colspan="6" class="muted">Yükleniyor…</td></tr>';

  try {
    let url;
    if (sub === "ders") {
      thead.innerHTML = "<tr><th>Kayıt</th><th>Öğrenci no</th><th>Ders</th><th>Dönem</th></tr>";
      url = `/api/obs/ogrenciler/${no}/ders-kayitlari?${ps}`;
    } else if (sub === "notlar") {
      thead.innerHTML = "<tr><th>Not</th><th>Öğrenci no</th><th>Ders</th><th>Vize</th><th>Final</th></tr>";
      url = `/api/obs/ogrenciler/${no}/notlar?${ps}`;
    } else {
      thead.innerHTML = "<tr><th>ID</th><th>Öğrenci no</th><th>Tarih</th><th>Durum</th></tr>";
      url = `/api/obs/ogrenciler/${no}/devamsizlik?${ps}`;
    }
    const data = await getJson(url);
    tbody.innerHTML = "";
    const rows = data.kayitlar || [];
    if (rows.length === 0) {
      tbody.innerHTML = '<tr><td colspan="6">Kayıt yok.</td></tr>';
    } else if (sub === "ders") {
      rows.forEach((r) => {
        const tr = document.createElement("tr");
        tr.innerHTML = `<td>${r.kayitId}</td><td>${r.ogrenciNo}</td><td>${escapeHtml(r.dersKodu)}</td><td>${escapeHtml(r.donem)}</td>`;
        tbody.appendChild(tr);
      });
    } else if (sub === "notlar") {
      rows.forEach((r) => {
        const tr = document.createElement("tr");
        tr.innerHTML = `<td>${r.notId}</td><td>${r.ogrenciNo}</td><td>${escapeHtml(r.dersKodu)}</td><td>${r.vize ?? "—"}</td><td>${r.final ?? "—"}</td>`;
        tbody.appendChild(tr);
      });
    } else {
      rows.forEach((r) => {
        const tr = document.createElement("tr");
        const tarih = r.tarih ?? "";
        tr.innerHTML = `<td>${r.devamsizlikId}</td><td>${r.ogrenciNo}</td><td>${escapeHtml(String(tarih))}</td><td>${escapeHtml(r.durum)}</td>`;
        tbody.appendChild(tr);
      });
    }
    renderPager($("ogrDetayPager"), {
      total: data.toplam,
      page: data.sayfa,
      pageSize: data.sayfaBoyutu,
      onPage: (np) => {
        state.ogrDetayPage = np;
        loadOgrenciDetayTab();
      },
    });
  } catch (e) {
    tbody.innerHTML = `<tr><td colspan="6" class="alert alert--error">${escapeHtml(e.message)}</td></tr>`;
  }
}

function bindGlobal() {
  $("dersBtn").addEventListener("click", () => {
    state.dersPage = 1;
    loadDersGlobal(1);
  });
  $("notBtn").addEventListener("click", () => {
    state.notPage = 1;
    loadNotGlobal(1);
  });
  $("devBtn").addEventListener("click", () => {
    state.devPage = 1;
    loadDevGlobal(1);
  });
  $("logBtn").addEventListener("click", () => loadLogs(state.logPage));
}

async function loadDersGlobal(page) {
  const q = $("dersQ").value.trim();
  const o = parseLong($("dersOgrNo").value);
  const ps = new URLSearchParams({ sayfa: String(page), sayfaBoyutu: String(state.sayfaBoyutu) });
  if (q) ps.set("q", q);
  if (o != null) ps.set("ogrenciNo", String(o));
  const tbody = $("dersTbody");
  tbody.innerHTML = '<tr><td colspan="4" class="muted">Yükleniyor…</td></tr>';
  try {
    const data = await getJson(`/api/obs/ders-kayitlari?${ps}`);
    tbody.innerHTML = "";
    (data.kayitlar || []).forEach((r) => {
      const tr = document.createElement("tr");
      tr.innerHTML = `<td>${r.kayitId}</td><td>${r.ogrenciNo}</td><td>${escapeHtml(r.dersKodu)}</td><td>${escapeHtml(r.donem)}</td>`;
      tbody.appendChild(tr);
    });
    if ((data.kayitlar || []).length === 0) tbody.innerHTML = '<tr><td colspan="4">Kayıt yok.</td></tr>';
    state.dersPage = data.sayfa;
    renderPager($("dersPager"), {
      total: data.toplam,
      page: data.sayfa,
      pageSize: data.sayfaBoyutu,
      onPage: (np) => {
        state.dersPage = np;
        loadDersGlobal(np);
      },
    });
  } catch (e) {
    tbody.innerHTML = `<tr><td colspan="4" class="alert alert--error">${escapeHtml(e.message)}</td></tr>`;
  }
}

async function loadNotGlobal(page) {
  const q = $("notQ").value.trim();
  const o = parseLong($("notOgrNo").value);
  const ps = new URLSearchParams({ sayfa: String(page), sayfaBoyutu: String(state.sayfaBoyutu) });
  if (q) ps.set("q", q);
  if (o != null) ps.set("ogrenciNo", String(o));
  const tbody = $("notTbody");
  tbody.innerHTML = '<tr><td colspan="5" class="muted">Yükleniyor…</td></tr>';
  try {
    const data = await getJson(`/api/obs/notlar?${ps}`);
    tbody.innerHTML = "";
    (data.kayitlar || []).forEach((r) => {
      const tr = document.createElement("tr");
      tr.innerHTML = `<td>${r.notId}</td><td>${r.ogrenciNo}</td><td>${escapeHtml(r.dersKodu)}</td><td>${r.vize ?? "—"}</td><td>${r.final ?? "—"}</td>`;
      tbody.appendChild(tr);
    });
    if ((data.kayitlar || []).length === 0) tbody.innerHTML = '<tr><td colspan="5">Kayıt yok.</td></tr>';
    state.notPage = data.sayfa;
    renderPager($("notPager"), {
      total: data.toplam,
      page: data.sayfa,
      pageSize: data.sayfaBoyutu,
      onPage: (np) => {
        state.notPage = np;
        loadNotGlobal(np);
      },
    });
  } catch (e) {
    tbody.innerHTML = `<tr><td colspan="5" class="alert alert--error">${escapeHtml(e.message)}</td></tr>`;
  }
}

async function loadDevGlobal(page) {
  const q = $("devQ").value.trim();
  const o = parseLong($("devOgrNo").value);
  const ps = new URLSearchParams({ sayfa: String(page), sayfaBoyutu: String(state.sayfaBoyutu) });
  if (q) ps.set("q", q);
  if (o != null) ps.set("ogrenciNo", String(o));
  const tbody = $("devTbody");
  tbody.innerHTML = '<tr><td colspan="4" class="muted">Yükleniyor…</td></tr>';
  try {
    const data = await getJson(`/api/obs/devamsizlik?${ps}`);
    tbody.innerHTML = "";
    (data.kayitlar || []).forEach((r) => {
      const tr = document.createElement("tr");
      const tarih = r.tarih ?? "";
      tr.innerHTML = `<td>${r.devamsizlikId}</td><td>${r.ogrenciNo}</td><td>${escapeHtml(String(tarih))}</td><td>${escapeHtml(r.durum)}</td>`;
      tbody.appendChild(tr);
    });
    if ((data.kayitlar || []).length === 0) tbody.innerHTML = '<tr><td colspan="4">Kayıt yok.</td></tr>';
    state.devPage = data.sayfa;
    renderPager($("devPager"), {
      total: data.toplam,
      page: data.sayfa,
      pageSize: data.sayfaBoyutu,
      onPage: (np) => {
        state.devPage = np;
        loadDevGlobal(np);
      },
    });
  } catch (e) {
    tbody.innerHTML = `<tr><td colspan="4" class="alert alert--error">${escapeHtml(e.message)}</td></tr>`;
  }
}

async function loadLogs(page) {
  const ps = new URLSearchParams({ sayfa: String(page), sayfaBoyutu: String(state.sayfaBoyutu) });
  const tbody = $("logTbody");
  tbody.innerHTML = '<tr><td colspan="6" class="muted">Yükleniyor…</td></tr>';
  try {
    const data = await getJson(`/api/obs/sistem-loglari?${ps}`);
    tbody.innerHTML = "";
    (data.kayitlar || []).forEach((r) => {
      const tr = document.createElement("tr");
      const t = r.tarih ? new Date(r.tarih).toLocaleString("tr-TR") : "—";
      tr.innerHTML = `<td>${escapeHtml(t)}</td><td>${escapeHtml(r.islemYapan)}</td><td>${escapeHtml(r.degisenVeri)}</td><td>${escapeHtml(r.eski ?? "—")}</td><td>${escapeHtml(r.yeni ?? "—")}</td><td>${escapeHtml(r.mesaj ?? "—")}</td>`;
      tbody.appendChild(tr);
    });
    if ((data.kayitlar || []).length === 0) tbody.innerHTML = '<tr><td colspan="6">Kayıt yok.</td></tr>';
    state.logPage = data.sayfa;
    renderPager($("logPager"), {
      total: data.toplam,
      page: data.sayfa,
      pageSize: data.sayfaBoyutu,
      onPage: (np) => {
        state.logPage = np;
        loadLogs(np);
      },
    });
  } catch (e) {
    tbody.innerHTML = `<tr><td colspan="6" class="alert alert--error">${escapeHtml(e.message)}</td></tr>`;
  }
}

let seciliEskiNo = null;

function bindSenkron() {
  const fetchApi = (path, opts = {}) =>
    fetch(apiUrl(path), {
      headers: { "Content-Type": "application/json", ...opts.headers },
      ...opts,
    });

  $("btnAra").addEventListener("click", async () => {
    $("aramaHata").hidden = true;
    $("islemSonuc").hidden = true;
    const tckn = $("tckn").value.trim();
    const noRaw = $("ogrenciNo").value.trim();
    const ogrenciNo = parseLong(noRaw);
    if (!tckn && ogrenciNo === null) {
      $("aramaHata").textContent = "TCKN veya öğrenci numarası girin.";
      $("aramaHata").hidden = false;
      return;
    }
    const params = new URLSearchParams();
    if (tckn) params.set("tckn", tckn);
    if (ogrenciNo !== null) params.set("ogrenciNo", String(ogrenciNo));
    $("btnAra").disabled = true;
    try {
      const res = await fetchApi(`/api/ogrenci/lookup?${params}`);
      const data = await res.json().catch(() => ({}));
      if (!res.ok) {
        $("aramaHata").textContent = data.error || "Kayıt bulunamadı.";
        $("aramaHata").hidden = false;
        $("sonucPanel").hidden = true;
        return;
      }
      seciliEskiNo = data.ogrenciNo;
      $("adSoyad").textContent = `${data.ad} ${data.soyad}`;
      $("outTckn").textContent = data.tckn;
      $("outNo").textContent = String(data.ogrenciNo);
      $("cntDers").textContent = String(data.dersKayitSayisi);
      $("cntNot").textContent = String(data.notSayisi);
      $("cntDev").textContent = String(data.devamsizlikSayisi);
      $("yeniNo").value = "";
      $("senkronHata").hidden = true;
      $("sonucPanel").hidden = false;
    } catch {
      $("aramaHata").textContent = "Bağlantı hatası.";
      $("aramaHata").hidden = false;
    } finally {
      $("btnAra").disabled = false;
    }
  });

  $("btnSenkron").addEventListener("click", async () => {
    $("senkronHata").hidden = true;
    $("islemSonuc").hidden = true;
    const yeni = parseLong($("yeniNo").value);
    if (yeni === null) {
      $("senkronHata").textContent = "Yeni numarayı girin.";
      $("senkronHata").hidden = false;
      return;
    }
    if (seciliEskiNo === null) {
      $("senkronHata").textContent = "Önce kayıt seçin.";
      $("senkronHata").hidden = false;
      return;
    }
    const islemYapan = $("islemYapan").value.trim() || "Yönetim";
    $("btnSenkron").disabled = true;
    try {
      const res = await fetchApi("/api/ogrenci/sync-ogrenci-no", {
        method: "POST",
        body: JSON.stringify({
          eskiOgrenciNo: seciliEskiNo,
          yeniOgrenciNo: yeni,
          islemYapan,
        }),
      });
      const data = await res.json().catch(() => ({}));
      if (!res.ok) {
        $("senkronHata").textContent = data.mesaj || "İşlem tamamlanamadı.";
        $("senkronHata").hidden = false;
        return;
      }
      const lines = [];
      if (data.anaTabloGuncellenen != null) lines.push(`Ana tablo: ${data.anaTabloGuncellenen}`);
      if (data.dersKayitlariGuncellenen != null) lines.push(`Ders kayıtları: ${data.dersKayitlariGuncellenen}`);
      if (data.notlarGuncellenen != null) lines.push(`Notlar: ${data.notlarGuncellenen}`);
      if (data.devamsizlikGuncellenen != null) lines.push(`Devamsızlık: ${data.devamsizlikGuncellenen}`);
      $("islemMesaj").textContent = "Güncelleme tamamlandı.";
      const ul = $("islemDetay");
      ul.innerHTML = "";
      lines.forEach((t) => {
        const li = document.createElement("li");
        li.textContent = t;
        ul.appendChild(li);
      });
      $("islemSonuc").hidden = false;
      seciliEskiNo = yeni;
      $("outNo").textContent = String(yeni);
      $("yeniNo").value = "";
    } catch {
      $("senkronHata").textContent = "Bağlantı hatası.";
      $("senkronHata").hidden = false;
    } finally {
      $("btnSenkron").disabled = false;
    }
  });
}

bindOgrenciler();
bindGlobal();
bindSenkron();
showView("genel");
