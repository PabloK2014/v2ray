const API = "http://localhost:5000";
let token = localStorage.getItem("admin_token") || "";
let currentUserId = null;
let users = [];

// ---------------------------------------------------------------------------
// Auth
// ---------------------------------------------------------------------------

function login() {
  token = document.getElementById("token-input").value.trim();
  loadUsers()
    .then(() => {
      localStorage.setItem("admin_token", token);
      document.getElementById("login-screen").classList.add("hidden");
      document.getElementById("main-screen").classList.remove("hidden");
    })
    .catch(() => {
      document.getElementById("login-error").classList.remove("hidden");
    });
}

// Если токен уже сохранён — пробуем сразу войти
if (token) {
  loadUsers()
    .then(() => {
      document.getElementById("login-screen").classList.add("hidden");
      document.getElementById("main-screen").classList.remove("hidden");
    })
    .catch(() => {
      token = "";
      localStorage.removeItem("admin_token");
    });
}

// ---------------------------------------------------------------------------
// API helpers
// ---------------------------------------------------------------------------

function apiFetch(path, options = {}) {
  return fetch(API + path, {
    ...options,
    headers: {
      "Content-Type": "application/json",
      Authorization: `Bearer ${token}`,
      ...(options.headers || {}),
    },
  }).then((r) => {
    if (!r.ok) throw new Error(r.status);
    if (r.status === 204) return null;
    return r.json();
  });
}

// ---------------------------------------------------------------------------
// Users
// ---------------------------------------------------------------------------

async function loadUsers() {
  users = await apiFetch("/api/users");
  renderUserList();
}

function renderUserList() {
  const ul = document.getElementById("user-list");
  ul.innerHTML = "";
  users.forEach((u) => {
    const li = document.createElement("li");
    li.dataset.id = u.id;
    if (u.id === currentUserId) li.classList.add("active");
    li.innerHTML = `
      <span>${u.username}</span>
      <span class="user-badge">${u.config_count}</span>
    `;
    li.addEventListener("click", () => selectUser(u.id));
    ul.appendChild(li);
  });
}

async function createUser() {
  const input = document.getElementById("new-username");
  const username = input.value.trim();
  if (!username) return;
  await apiFetch("/api/users", {
    method: "POST",
    body: JSON.stringify({ username }),
  });
  input.value = "";
  await loadUsers();
}

async function deleteUser() {
  if (!currentUserId) return;
  const user = users.find((u) => u.id === currentUserId);
  if (!confirm(`Удалить пользователя "${user.username}" и все его серверы?`)) return;
  await apiFetch(`/api/users/${currentUserId}`, { method: "DELETE" });
  currentUserId = null;
  document.getElementById("user-panel").classList.add("hidden");
  document.getElementById("empty-state").classList.remove("hidden");
  await loadUsers();
}

async function selectUser(id) {
  currentUserId = id;
  const user = users.find((u) => u.id === id);

  document.getElementById("empty-state").classList.add("hidden");
  document.getElementById("user-panel").classList.remove("hidden");
  document.getElementById("user-title").textContent = user.username;
  document.getElementById("sub-url").textContent =
    `${API}/sub/${encodeURIComponent(user.username)}`;

  renderUserList(); // обновить выделение
  await loadConfigs();
}

// ---------------------------------------------------------------------------
// Configs
// ---------------------------------------------------------------------------

async function loadConfigs() {
  const configs = await apiFetch(`/api/users/${currentUserId}/configs`);
  renderConfigs(configs);
}

function getProtocolTag(uri) {
  if (uri.startsWith("vless://"))            return ["VLESS",    "tag-vless"];
  if (uri.startsWith("vmess://"))            return ["VMess",    "tag-vmess"];
  if (uri.startsWith("trojan://"))           return ["Trojan",   "tag-trojan"];
  if (uri.startsWith("ss://"))               return ["SS",       "tag-ss"];
  if (uri.startsWith("hysteria2://") || uri.startsWith("hy2://")) return ["Hy2", "tag-hy2"];
  if (uri.startsWith("tuic://"))             return ["TUIC",     "tag-tuic"];
  if (uri.startsWith("naive"))               return ["Naive",    "tag-naive"];
  if (uri.startsWith("wireguard://"))        return ["WG",       "tag-wg"];
  return ["Other", "tag-other"];
}

function renderConfigs(configs) {
  document.getElementById("config-count").textContent = configs.length;
  const ul = document.getElementById("config-list");
  ul.innerHTML = "";

  configs.forEach((c) => {
    const [label, tagClass] = getProtocolTag(c.uri);
    const li = document.createElement("li");
    li.innerHTML = `
      <div class="config-info">
        <span class="config-remarks">${c.remarks || "(без названия)"}</span>
        <span class="config-type">${truncate(c.uri, 80)}</span>
      </div>
      <span class="tag ${tagClass}">${label}</span>
      <button class="btn-icon" onclick="deleteConfig(${c.id})">✕</button>
    `;
    ul.appendChild(li);
  });

  // Обновим счётчик в сайдбаре
  const user = users.find((u) => u.id === currentUserId);
  if (user) user.config_count = configs.length;
  renderUserList();
}

async function addConfigs() {
  const raw = document.getElementById("uri-input").value.trim();
  if (!raw) return;
  await apiFetch(`/api/users/${currentUserId}/configs`, {
    method: "POST",
    body: JSON.stringify({ uris: raw }),
  });
  document.getElementById("uri-input").value = "";
  await loadConfigs();
}

async function replaceConfigs() {
  const raw = document.getElementById("uri-input").value.trim();
  if (!raw) return;
  if (!confirm("Заменить ВСЕ серверы пользователя новыми?")) return;
  await apiFetch(`/api/users/${currentUserId}/configs`, {
    method: "PUT",
    body: JSON.stringify({ uris: raw }),
  });
  document.getElementById("uri-input").value = "";
  await loadConfigs();
}

async function deleteConfig(id) {
  await apiFetch(`/api/configs/${id}`, { method: "DELETE" });
  await loadConfigs();
}

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------

function truncate(str, n) {
  return str.length > n ? str.slice(0, n) + "…" : str;
}

// Enter в поле имени пользователя
document.getElementById("new-username")?.addEventListener("keydown", (e) => {
  if (e.key === "Enter") createUser();
});

document.getElementById("token-input")?.addEventListener("keydown", (e) => {
  if (e.key === "Enter") login();
});
