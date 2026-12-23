/* ============ AI Bridge Web Console ============ */
"use strict";

/* ---------- 状态 ---------- */
const STORAGE_KEY = "aibridge-webconsole-state";

const state = {
  device: { type: "editor" },
  view: "device-select",
  groups: [],          // /api/commands 返回的分组
  commands: [],        // 扁平命令表
  selected: null,      // 选中的命令名
  executing: false,
  abortCtrl: null,
  commandCache: {},    // name -> command 元数据
  codeDraft: null,     // CodeExecute 面板的代码草稿（切换命令时保留）
  history: [],         // 运行历史（仅内存，不持久化）
};

function loadState() {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return;
    const saved = JSON.parse(raw);
    if (saved.device && (saved.device.type === "editor" || saved.device.type === "player" || saved.device.type === "relay")) {
      state.device = saved.device;
      if (saved.device.type === "player" && saved.device.ip && !saved.device.url) {
        state.device.url = "http://" + saved.device.ip + ":" + (saved.device.port || "27182");
      }
    }
    if (saved.selected) state.selected = saved.selected;
  } catch (e) { /* 忽略损坏的状态 */ }
}

function saveState() {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify({
      device: state.device,
      selected: state.selected,
    }));
  } catch (e) { /* localStorage 不可用时忽略 */ }
}

/* ---------- API ---------- */
async function api(path, options) {
  const res = await fetch(path, options);
  const text = await res.text();
  let json = null;
  try { json = JSON.parse(text); } catch (e) { json = text; }
  if (!res.ok) {
    const msg = (json && typeof json === "object" && json.error) ? json.error : ("HTTP " + res.status);
    throw new Error(msg);
  }
  return json;
}

function postJson(path, body, signal) {
  return api(path, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
    signal,
  });
}

function playerUrl() {
  if (state.device.type !== "player") return null;
  const ip = document.getElementById("player-ip").value.trim() || state.device.ip || "";
  const port = document.getElementById("player-port").value.trim() || "27182";
  return "http://" + ip + ":" + port;
}

/* 中继连接信息（非空时执行请求携带 relay 字段） */
function relayTarget() {
  if (state.device.type !== "relay") return null;
  let server = document.getElementById("relay-server").value.trim() || state.device.serverUrl || "";
  if (server && !/^https?:\/\//i.test(server)) server = "http://" + server;
  const device = document.getElementById("relay-device").value.trim() || state.device.deviceId || "";
  const pwd = document.getElementById("relay-password").value || state.device.password || "";
  return server ? { serverUrl: server, deviceId: device, password: pwd } : null;
}

/* ---------- 视图切换 ---------- */
const VIEWS = ["view-device-select", "view-console", "view-history"];

function showView(name) {
  state.view = name;
  for (const id of VIEWS) {
    document.getElementById(id).classList.toggle("hidden", id !== name);
  }
}

/* ---------- 工具 ---------- */
function escapeHtml(text) {
  return String(text)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function formatTime(ts) {
  const d = new Date(ts);
  const pad = n => String(n).padStart(2, "0");
  return pad(d.getHours()) + ":" + pad(d.getMinutes()) + ":" + pad(d.getSeconds());
}

function isComplexParam(param) {
  const raw = param.rawType || "";
  return raw === "Object"
    || raw.indexOf("[]") >= 0
    || raw.indexOf("List") >= 0
    || raw.indexOf("Array") >= 0
    || raw.indexOf("Dictionary") >= 0
    || raw.indexOf("JToken") >= 0;
}

/* 递归高亮 JSON 对象 */
function highlightJson(value, depth) {
  depth = depth || 0;
  if (depth > 6) return escapeHtml(String(value));

  if (value === null || value === undefined) return '<span class="result-json-null">null</span>';
  const t = typeof value;

  if (t === "string") {
    return '<span class="result-json-string">"' + escapeHtml(value) + '"</span>';
  }
  if (t === "number" || t === "boolean") {
    return '<span class="result-json-' + (t === "number" ? "number" : "bool") + '">' + escapeHtml(String(value)) + "</span>";
  }
  if (Array.isArray(value)) {
    if (value.length === 0) return "[]";
    const items = value.map(v => highlightJson(v, depth + 1));
    return "[<br>" + items.map(i => "&nbsp;&nbsp;".repeat(depth + 1) + i).join(",<br>") + "<br>" + "&nbsp;&nbsp;".repeat(depth) + "]";
  }
  if (t === "object") {
    const keys = Object.keys(value);
    if (keys.length === 0) return "{}";
    const items = keys.map(k =>
      '<span class="result-json-key">"' + escapeHtml(k) + '"</span>: ' + highlightJson(value[k], depth + 1));
    return "{<br>" + items.map(i => "&nbsp;&nbsp;".repeat(depth + 1) + i).join(",<br>") + "<br>" + "&nbsp;&nbsp;".repeat(depth) + "}";
  }
  return escapeHtml(String(value));
}

/* 日志行着色（CodeExecute 输出） */
function renderLogLines(text) {
  return String(text).split("\n").map(line => {
    let cls = "log-line-plain";
    if (/^\[ERROR\]|^\[EXCEPTION\]/.test(line)) cls = "log-line-error";
    else if (/^\[WARNING\]/.test(line)) cls = "log-line-warning";
    else if (/^\[INFO\]/.test(line)) cls = "log-line-info";
    return '<div class="' + cls + '">' + escapeHtml(line) + "</div>";
  }).join("");
}

/* ---------- 设备选择 ---------- */
function initDeviceSelect() {
  const cards = document.querySelectorAll(".device-card");
  cards.forEach(card => {
    card.addEventListener("click", () => {
      const type = card.dataset.device;
      state.device.type = type;
      cards.forEach(c => c.classList.toggle("selected", c === card));
      saveState();
    });
  });

  document.getElementById("btn-test-device").addEventListener("click", testDevice);
  document.getElementById("btn-enter-console").addEventListener("click", enterConsole);

  // 输入即存（记忆 relay / player 配置）
  ["relay-server", "relay-device", "relay-password", "player-ip", "player-port"].forEach(id => {
    document.getElementById(id).addEventListener("input", () => {
      if (id.startsWith("relay-")) {
        state.device.serverUrl = document.getElementById("relay-server").value.trim();
        state.device.deviceId = document.getElementById("relay-device").value.trim();
        state.device.password = document.getElementById("relay-password").value;
      } else {
        state.device.ip = document.getElementById("player-ip").value.trim();
        state.device.port = document.getElementById("player-port").value.trim() || "27182";
        state.device.url = "http://" + state.device.ip + ":" + state.device.port;
      }
      saveState();
    });
  });

  // 从记忆恢复
  const card = document.getElementById("card-" + state.device.type) || document.getElementById("card-editor");
  card.classList.add("selected");
  if (state.device.ip) document.getElementById("player-ip").value = state.device.ip;
  if (state.device.port) document.getElementById("player-port").value = state.device.port;
  if (state.device.serverUrl) document.getElementById("relay-server").value = state.device.serverUrl;
  if (state.device.deviceId) document.getElementById("relay-device").value = state.device.deviceId;
  if (state.device.password) document.getElementById("relay-password").value = state.device.password;
}

async function testDevice() {
  const resultEl = document.getElementById("device-test-result");
  resultEl.className = "test-result";
  resultEl.textContent = "测试中...";

  try {
    if (state.device.type === "editor") {
      const health = await api("/api/health");
      resultEl.className = "test-result ok";
      resultEl.textContent = "Editor 服务正常：" + health.commands + " 个命令已注册";
    } else if (state.device.type === "relay") {
      const relay = relayTarget();
      if (!relay || !relay.serverUrl || !relay.deviceId) {
        resultEl.className = "test-result fail";
        resultEl.textContent = "请先填写中继服务器地址与设备名";
        return;
      }
      const result = await postJson("/api/relay/health", relay);
      if (result.ok && result.online) {
        resultEl.className = "test-result ok";
        resultEl.textContent = "设备在线：" + relay.deviceId + "（" + relay.serverUrl + "）";
      } else if (result.ok) {
        resultEl.className = "test-result fail";
        resultEl.textContent = "服务器可达，但设备不在线（手机未连接中继）";
      } else {
        resultEl.className = "test-result fail";
        resultEl.textContent = "中继服务器连接失败：" + (result.error || "无法访问");
      }
    } else {
      const url = playerUrl();
      if (!url || url === "http://:27182") {
        resultEl.className = "test-result fail";
        resultEl.textContent = "请先填写 Player IP 地址";
        return;
      }
      const result = await postJson("/api/player/health", { url });
      if (result.ok && result.health && result.health.ready) {
        resultEl.className = "test-result ok";
        resultEl.textContent = "Player 已连接：" + url;
      } else {
        resultEl.className = "test-result fail";
        resultEl.textContent = "Player 连接失败：" + (result.error || "服务未就绪");
      }
    }
  } catch (e) {
    resultEl.className = "test-result fail";
    resultEl.textContent = "连接失败：" + e.message;
  }
}

async function enterConsole() {
  if (state.device.type === "player") {
    state.device.ip = document.getElementById("player-ip").value.trim();
    state.device.port = document.getElementById("player-port").value.trim() || "27182";
    state.device.url = "http://" + state.device.ip + ":" + state.device.port;
    if (!state.device.ip) {
      const resultEl = document.getElementById("device-test-result");
      resultEl.className = "test-result fail";
      resultEl.textContent = "请先填写 Player IP 地址";
      return;
    }
    saveState();
  } else if (state.device.type === "relay") {
    state.device.serverUrl = document.getElementById("relay-server").value.trim();
    if (state.device.serverUrl && !/^https?:\/\//i.test(state.device.serverUrl)) {
      state.device.serverUrl = "http://" + state.device.serverUrl;
    }
    state.device.deviceId = document.getElementById("relay-device").value.trim();
    state.device.password = document.getElementById("relay-password").value;
    if (!state.device.serverUrl || !state.device.deviceId) {
      const resultEl = document.getElementById("device-test-result");
      resultEl.className = "test-result fail";
      resultEl.textContent = "请先填写中继服务器地址与设备名";
      return;
    }
    saveState();
  }


  try {
    await loadCommands();
    renderCommandTree();
    showView("view-console");
    updateDeviceBadges();
    selectCommand(state.selected || (state.commands.length ? state.commands[0].name : null));
  } catch (e) {
    const resultEl = document.getElementById("device-test-result");
    resultEl.className = "test-result fail";
    resultEl.textContent = "加载命令列表失败：" + e.message;
  }
}

async function loadCommands() {
  const data = await api("/api/commands");
  state.groups = data.groups || [];
  state.commands = [];
  state.commandCache = {};
  for (const group of state.groups) {
    for (const cmd of group.commands) {
      state.commands.push(cmd);
      state.commandCache[cmd.name] = cmd;
    }
  }
}

/* ---------- 命令列表（左侧） ---------- */
function renderCommandTree() {
  const tree = document.getElementById("command-tree");
  tree.innerHTML = "";

  const query = document.getElementById("command-search").value.trim().toLowerCase();

  // CodeExecute 特殊入口置顶
  const codeEntry = state.commands.find(c => c.isCodeExecute);
  if (codeEntry && (!query || codeEntry.name.toLowerCase().indexOf(query) >= 0 || "代码执行".indexOf(query) >= 0)) {
    tree.appendChild(createGroupBlock([{ label: "特殊", commands: [codeEntry] }], query, true));
  }

  for (const group of state.groups) {
    let cmds = group.commands;
    if (codeEntry) cmds = cmds.filter(c => !c.isCodeExecute);
    if (query) {
      cmds = cmds.filter(c =>
        c.name.toLowerCase().indexOf(query) >= 0 ||
        (c.description && c.description.toLowerCase().indexOf(query) >= 0));
    }
    if (!cmds.length) continue;

    const title = document.createElement("div");
    title.className = "command-group-title";
    title.textContent = group.category;
    tree.appendChild(title);

    for (const cmd of cmds) {
      tree.appendChild(createCommandItem(cmd));
    }
  }
}

function createGroupBlock(groups, query) {
  const frag = document.createDocumentFragment();
  for (const group of groups) {
    const title = document.createElement("div");
    title.className = "command-group-title";
    title.textContent = group.label;
    frag.appendChild(title);
    for (const cmd of group.commands) {
      frag.appendChild(createCommandItem(cmd));
    }
  }
  return frag;
}

function createCommandItem(cmd) {
  const item = document.createElement("div");
  item.className = "command-item" + (state.selected === cmd.name ? " selected" : "");
  item.dataset.name = cmd.name;

  const name = document.createElement("span");
  name.className = "cmd-name";
  name.textContent = cmd.name;
  name.title = cmd.description || "";
  item.appendChild(name);

  if (cmd.isCodeExecute) {
    const tag = document.createElement("span");
    tag.className = "cmd-tag";
    tag.textContent = "代码执行";
    item.appendChild(tag);
  }
  if (cmd.supportedByPlayer) {
    const tag = document.createElement("span");
    tag.className = "cmd-player";
    tag.textContent = "Player";
    item.appendChild(tag);
  }

  item.addEventListener("click", () => selectCommand(cmd.name));
  return item;
}

function refreshCommandTreeSelection() {
  const items = document.querySelectorAll(".command-item");
  items.forEach(el => el.classList.toggle("selected", el.dataset.name === state.selected));
}

/* ---------- 命令详情（右侧） ---------- */
function selectCommand(name) {
  if (!name) return;
  state.selected = name;
  saveState();
  refreshCommandTreeSelection();
  renderCommandDetail();
}

function renderCommandDetail() {
  const cmd = state.commandCache[state.selected];
  const container = document.getElementById("command-detail");
  if (!cmd) {
    container.innerHTML = '<div class="placeholder">← 从左侧选择一个命令</div>';
    return;
  }

  // 特殊：CodeExecute 直接在右侧面板渲染专用编辑器
  if (cmd.isCodeExecute) {
    renderCodeExecutePanel(cmd, container);
    return;
  }

  // 特殊：截图命令渲染专用预览面板
  if (isScreenshotCmd(cmd)) {
    renderScreenshotPanel(cmd, container);
    return;
  }

  const isPlayer = state.device.type === "player";
  const canForward = isPlayer && cmd.supportedByPlayer;

  let html = "";
  html += '<div class="detail-header">';
  html += '<div class="detail-title">' + escapeHtml(cmd.name) + "</div>";
  html += '<div class="detail-meta">';
  html += '<span class="detail-chip">' + escapeHtml(cmd.category || "") + "</span>";
  html += isPlayer
    ? '<span class="detail-chip player">目标：' + escapeHtml(state.device.url) + "</span>"
    : '<span class="detail-chip">目标：Unity Editor</span>';
  if (canForward) html += '<span class="detail-chip player">将转发到 Player 执行</span>';
  if (!canForward && isPlayer) html += '<span class="detail-chip">该命令不支持 Player 转发，将在 Editor 执行</span>';
  html += "</div>";
  if (cmd.description) html += '<div class="detail-desc">' + escapeHtml(cmd.description) + "</div>";
  if (cmd.example) {
    html += '<details class="detail-example"><summary>示例（CLI）</summary><div style="margin-top:8px">' + escapeHtml(cmd.example) + "</div></details>";
  }
  html += "</div>";

  // 参数表单
  html += '<div class="param-form"><div class="param-form-title">参数</div>';
  const params = cmd.parameters || [];
  if (!params.length) {
    html += '<div class="param-desc" style="margin-bottom:8px">该命令无参数</div>';
  }
  for (const p of params) {
    html += renderParamRow(p);
  }
  html += "</div>";

  // 执行区
  html += '<div class="execute-bar">';
  html += '<button id="btn-execute" class="btn primary">执行</button>';
  html += '<button id="btn-cancel-exec" class="btn secondary hidden">取消</button>';
  html += '<span id="exec-status" class="execute-status"></span>';
  html += "</div>";

  html += '<div class="output-header">输出</div>';
  html += '<div id="command-output" class="output-area"></div>';

  container.innerHTML = html;

  document.getElementById("btn-execute").addEventListener("click", () => executeSelectedCommand(cmd));
  document.getElementById("btn-cancel-exec").addEventListener("click", cancelExecution);
}

/* ---------- CodeExecute 内嵌面板（右侧） ---------- */
const DEFAULT_CODE = "using UnityEngine;\n\nDebug.Log(\"Hello from Web Console\");\nreturn 42;";

function renderCodeExecutePanel(cmd, container) {
  const isPlayer = state.device.type === "player";
  const code = state.codeDraft !== null && state.codeDraft !== undefined ? state.codeDraft : DEFAULT_CODE;

  container.innerHTML =
    '<div class="detail-header">' +
    '<div class="detail-title">' + escapeHtml(cmd.name) + "</div>" +
    '<div class="detail-meta">' +
    '<span class="detail-chip">' + escapeHtml(cmd.category || "") + "</span>" +
    (isPlayer
      ? '<span class="detail-chip player">目标：' + escapeHtml(state.device.url) + "</span>"
      : '<span class="detail-chip">目标：Unity Editor</span>') +
    (isPlayer ? '<span class="detail-chip player">将转发到 Player 执行（需 HybridCLR）</span>' : "") +
    "</div>" +
    (cmd.description ? '<div class="detail-desc">' + escapeHtml(cmd.description) + "</div>" : "") +
    (cmd.example
      ? '<details class="detail-example"><summary>示例（CLI）</summary><div style="margin-top:8px">' + escapeHtml(cmd.example) + "</div></details>"
      : "") +
    "</div>" +

    // 代码编辑器
    '<div class="code-inline-editor">' +
    '<div class="editor-wrap">' +
    '<div id="editor-gutter" class="editor-gutter"></div>' +
    '<textarea id="code-input" class="code-input" spellcheck="false" autocomplete="off"' +
    '  placeholder="// 粘贴 C# 代码：只需要 using 和逻辑，不需要写方法。&#10;// 例如：&#10;// using UnityEngine;&#10;// Debug.Log(&quot;Hello from Web Console&quot;);&#10;// return 42;&#10;">' +
    escapeHtml(code) +
    "</textarea>" +
    "</div>" +
    '<div class="code-hint">代码会被自动包装为 <code>public static object CodeExecutor.Execute()</code>；Player 执行需安装 HybridCLR。</div>' +
    "</div>" +

    // 工具条：超时 / 文件 / 执行
    '<div class="code-inline-toolbar">' +
    '<label class="tool-label" title="执行超时（毫秒）">超时' +
    '<input type="number" id="code-timeout" value="30000" min="1000" max="300000" step="1000">' +
    "</label>" +
    '<label class="tool-label" title="可选：直接指定 Editor 机器上的 .cs 文件完整路径（与代码框二选一）">文件' +
    '<input type="text" id="code-file" placeholder="C:/path/to/code.cs" spellcheck="false">' +
    "</label>" +
    '<button id="btn-code-run" class="btn primary">执行</button>' +
    '<button id="btn-code-cancel" class="btn secondary hidden">取消</button>' +
    '<span id="code-status" class="execute-status"></span>' +
    "</div>" +

    // 输出区
    '<div class="code-inline-output">' +
    '<div class="output-header">输出</div>' +
    '<div id="code-output" class="output-area"></div>' +
    "</div>";

  const input = document.getElementById("code-input");
  const gutter = document.getElementById("editor-gutter");
  input.addEventListener("scroll", () => { gutter.scrollTop = input.scrollTop; });
  input.addEventListener("input", () => {
    state.codeDraft = input.value;
    syncGutter();
  });
  input.addEventListener("keydown", e => {
    if (e.key === "Tab") {
      e.preventDefault();
      const start = input.selectionStart;
      const end = input.selectionEnd;
      input.value = input.value.substring(0, start) + "    " + input.value.substring(end);
      input.selectionStart = input.selectionEnd = start + 4;
      state.codeDraft = input.value;
      syncGutter();
    }
  });
  document.getElementById("btn-code-run").addEventListener("click", runCodeExecute);
  document.getElementById("btn-code-cancel").addEventListener("click", cancelExecution);
  syncGutter();
}

/* ---------- 截图命令内嵌面板（右侧） ---------- */
function isScreenshotCmd(cmd) {
  return cmd && (cmd.name === "ScreenshotCommand_Image" || cmd.name === "ScreenshotCommand_Gif");
}

function renderScreenshotPanel(cmd, container) {
  const isPlayer = state.device.type === "player";
  const canForward = isPlayer && cmd.supportedByPlayer;
  const isGif = cmd.name === "ScreenshotCommand_Gif";
  const params = cmd.parameters || [];

  let html = "";
  html += '<div class="detail-header">';
  html += '<div class="detail-title">' + escapeHtml(cmd.name) + "</div>";
  html += '<div class="detail-meta">';
  html += '<span class="detail-chip">' + escapeHtml(cmd.category || "") + "</span>";
  html += isPlayer
    ? '<span class="detail-chip player">目标：' + escapeHtml(state.device.url) + "</span>"
    : '<span class="detail-chip">目标：Unity Editor</span>';
  if (canForward) html += '<span class="detail-chip player">将转发到 Player 执行</span>';
  if (!canForward && isPlayer) html += '<span class="detail-chip">该命令不支持 Player 转发，将在 Editor 执行</span>';
  html += "</div>";
  if (cmd.description) html += '<div class="detail-desc">' + escapeHtml(cmd.description) + "</div>";
  html += "</div>";

  // 参数表单
  html += '<div class="param-form"><div class="param-form-title">参数</div>';
  if (!params.length) {
    html += '<div class="param-desc" style="margin-bottom:8px">该命令无参数</div>';
  }
  for (const p of params) {
    html += renderParamRow(p);
  }
  html += "</div>";

  // 执行工具条
  html += '<div class="execute-bar">';
  html += '<button id="btn-shot-run" class="btn primary">' + (isGif ? "录制 GIF" : "截图") + "</button>";
  html += '<button id="btn-shot-cancel" class="btn secondary hidden">取消</button>';
  html += '<span id="shot-status" class="execute-status"></span>';
  html += "</div>";

  // 输出区
  html += '<div class="output-header">输出</div>';
  html += '<div id="shot-output" class="output-area"></div>';

  container.innerHTML = html;

  document.getElementById("btn-shot-run").addEventListener("click", () => runScreenshot(cmd));
  document.getElementById("btn-shot-cancel").addEventListener("click", cancelExecution);
}

function showShotStatus(text, isError) {
  const el = document.getElementById("shot-status");
  if (!el) return;
  el.textContent = text;
  el.style.color = isError ? "var(--error)" : "var(--text-faint)";
}

async function runScreenshot(cmd) {
  if (state.executing) return;
  let params;
  try {
    params = collectParams(cmd);
  } catch (e) {
    showShotStatus(e.message, true);
    return;
  }

  // Player / 中继注入（与通用执行一致）
  if (state.device.type === "player" && cmd.supportedByPlayer) {
    params.url = state.device.url;
  }
  const relay = relayTarget();
  if (relay && (cmd.isCodeExecute || cmd.supportedByPlayer)) {
    params.relayServer = relay.serverUrl;
    params.relayDevice = relay.deviceId;
    params.relayPassword = relay.password;
  }

  // 输出区自带截图小图（result-image），无需单独大图预览
  await runExecution(cmd.name, params, 60000, "shot-output");
}

function renderParamRow(p) {
  const id = "param-" + p.name;
  const required = p.required;
  const complex = isComplexParam(p);
  const defaultStr = p.defaultValue === null || p.defaultValue === undefined
    ? ""
    : (typeof p.defaultValue === "object" ? JSON.stringify(p.defaultValue) : String(p.defaultValue));

  let control = "";
  let valueAttr = "";
  if (p.type === "boolean") {
    const checked = p.defaultValue === true ? " checked" : "";
    control = '<input type="checkbox" id="' + id + '"' + checked + ">";
  } else if (p.type === "integer" || p.type === "number") {
    const step = p.type === "integer" ? "1" : "any";
    valueAttr = defaultStr ? ' value="' + escapeHtml(defaultStr) + '"' : "";
    control = '<input type="number" id="' + id + '" step="' + step + '"' + valueAttr + ">";
  } else if (complex) {
    const bodyAttr = defaultStr ? ">" + escapeHtml(defaultStr) + "</textarea>" : ">";
    control = '<textarea id="' + id + '" placeholder="JSON 格式，如 {\"x\":100,\"y\":200}"' + bodyAttr;
  } else {
    valueAttr = defaultStr ? ' value="' + escapeHtml(defaultStr) + '"' : "";
    control = '<input type="text" id="' + id + '"' + valueAttr + ">";
  }

  return (
    '<div class="param-row">' +
    '<div class="param-label">' +
    (required ? '<span class="required">*</span> ' : "") +
    escapeHtml(p.name) +
    '<span class="param-type">' + escapeHtml(p.type) + (complex ? " · JSON" : "") + "</span>" +
    "</div>" +
    '<div class="param-control">' + control +
    (p.description ? '<div class="param-desc">' + escapeHtml(p.description) + "</div>" : "") +
    "</div>" +
    "</div>"
  );
}

function collectParams(cmd) {
  const params = {};
  for (const p of (cmd.parameters || [])) {
    const el = document.getElementById("param-" + p.name);
    if (!el) continue;

    if (p.type === "boolean") {
      params[p.name] = el.checked;
      continue;
    }

    const raw = el.value.trim();
    if (raw === "") {
      // 可选参数留空则不传；必填参数为空时阻止执行
      if (!p.required) continue;
      throw new Error("必填参数 " + p.name + " 不能为空");
    }

    if (p.type === "integer") {
      const n = parseInt(raw, 10);
      if (isNaN(n)) { throw new Error("参数 " + p.name + " 需要整数"); }
      params[p.name] = n;
    } else if (p.type === "number") {
      const n = parseFloat(raw);
      if (isNaN(n)) { throw new Error("参数 " + p.name + " 需要数字"); }
      params[p.name] = n;
    } else if (isComplexParam(p)) {
      try {
        params[p.name] = JSON.parse(raw);
      } catch (e) {
        throw new Error("参数 " + p.name + " 需要合法 JSON：" + e.message);
      }
    } else {
      params[p.name] = raw;
    }
  }
  return params;
}

/* ---------- 执行 ---------- */
async function executeSelectedCommand(cmd) {
  if (state.executing) return;

  let params;
  try {
    params = collectParams(cmd);
  } catch (e) {
    showExecStatus(e.message, true);
    return;
  }

  // Player 设备：注入 url 转发（仅支持 Player 的命令；CodeExecute 自带 url 逻辑）
  if (state.device.type === "player" && cmd.supportedByPlayer) {
    params.url = state.device.url;
  }

  const relay = relayTarget();
  if (relay && (cmd.isCodeExecute || cmd.supportedByPlayer)) {
    params.relayServer = relay.serverUrl;
    params.relayDevice = relay.deviceId;
    params.relayPassword = relay.password;
  }

  await runExecution(cmd.name, params, 60000, "command-output");
}

function showExecStatus(text, isError) {
  const el = document.getElementById("exec-status");
  if (!el) return;
  el.textContent = text;
  el.style.color = isError ? "var(--error)" : "var(--text-faint)";
}

async function runExecution(type, params, timeoutMs, outputElId, onResult) {
  if (state.executing) return;
  state.executing = true;
  state.abortCtrl = new AbortController();
  updateRunButtons(true);

  const outputEl = document.getElementById(outputElId);
  ensureGallery(outputEl);
  const startedAt = Date.now();
  const card = createResultCard();
  outputEl.prepend(card);
  setCardStatus(card, "running", "执行中...", type);

  let runSuccess = false, runResult = null, runError = null;
  try {
    const result = await postJson("/api/execute", {
      type,
      params,
      timeoutMs: timeoutMs || 60000,
    }, state.abortCtrl.signal);
    runResult = result;
    runSuccess = !!result.success;
    renderResultInto(card, result, Date.now() - startedAt);
    renderImageGallery(outputEl, result);
    if (onResult) onResult(card, result);
  } catch (e) {
    if (e.name === "AbortError") {
      runError = "已取消（服务端可能仍在执行）";
      setCardStatus(card, "cancelled", runError, type);
    } else {
      runError = "请求失败：" + e.message;
      setCardStatus(card, "error", runError, type);
    }
  } finally {
    pushHistory(type, runSuccess, runResult, runError, Date.now() - startedAt);
    state.executing = false;
    state.abortCtrl = null;
    updateRunButtons(false);
  }
}

function cancelExecution() {
  if (state.abortCtrl) {
    state.abortCtrl.abort();
  }
}

function updateRunButtons(executing) {
  const runBtns = document.querySelectorAll("#btn-execute, #btn-code-run, #btn-shot-run");
  const cancelBtns = document.querySelectorAll("#btn-cancel-exec, #btn-code-cancel, #btn-shot-cancel");
  runBtns.forEach(b => { b.disabled = executing; b.classList.toggle("hidden", executing); });
  cancelBtns.forEach(b => b.classList.toggle("hidden", !executing));
}

function createResultCard() {
  const card = document.createElement("div");
  card.className = "result-card";
  card.innerHTML =
    '<div class="result-head">' +
    '<span class="result-badge">...</span>' +
    '<span class="result-time"></span>' +
    '<span class="result-duration"></span>' +
    "</div>" +
    '<div class="result-body"></div>';
  return card;
}

function setCardStatus(card, status, text, type) {
  const badge = card.querySelector(".result-badge");
  card.classList.remove("success", "failure");
  if (status === "running") {
    badge.className = "result-badge";
    badge.textContent = "执行中";
  } else if (status === "cancelled") {
    badge.className = "result-badge";
    badge.textContent = "已取消";
  } else if (status === "error") {
    badge.className = "result-badge failure";
    badge.textContent = "失败";
  }
  card.querySelector(".result-time").textContent = formatTime(Date.now());
  if (text) {
    card.querySelector(".result-body").innerHTML = '<div class="result-error">' + escapeHtml(text) + "</div>";
  }
  if (type) {
    const title = card.querySelector(".result-time");
    title.textContent = type + " · " + title.textContent;
  }
}

function renderResultInto(card, result, durationMs) {
  card.classList.add(result.success ? "success" : "failure");
  const badge = card.querySelector(".result-badge");
  badge.className = "result-badge " + (result.success ? "success" : "failure");
  badge.textContent = result.success ? "成功" : "失败";
  card.querySelector(".result-duration").textContent = durationMs + " ms";

  const body = card.querySelector(".result-body");
  body.innerHTML = "";

  if (result.error) {
    const err = document.createElement("div");
    err.className = "result-error";
    err.textContent = result.error;
    body.appendChild(err);
  }

  if (result.data !== null && result.data !== undefined) {
    // 截图类命令：图片预览（Editor 端只有 filename，Player/中继端在 data.result 里）
    const shot = findShotFields(result.data);
    if (shot) {
      const imgUrl = resolveImageUrl(shot.downloadPath, shot.filename, result.data);
      if (imgUrl) {
        const img = document.createElement("img");
        img.className = "result-image";
        img.src = imgUrl;
        img.alt = "screenshot";
        img.addEventListener("click", () => openLightbox(imgUrl, img.alt));
        img.title = "点击放大";
        let retries = 3;
        img.addEventListener("error", () => {
          if (retries-- > 0) {
            setTimeout(() => { img.src = imgUrl + (imgUrl.indexOf("?") >= 0 ? "&" : "?") + "_retry=" + (3 - retries); }, 1200);
            return;
          }
          img.style.display = "none";
        });
        body.appendChild(img);
      }
    }
  }

  if (typeof result.data === "string") {
      const pre = document.createElement("pre");
      pre.innerHTML = renderLogLines(result.data);
      body.appendChild(pre);
    } else {
      const pre = document.createElement("pre");
      pre.innerHTML = highlightJson(result.data);
      body.appendChild(pre);
    }

  if (result.executionTime) {
    card.querySelector(".result-duration").textContent += " · 命令耗时 " + result.executionTime + " ms";
  }
}
// 通用图片查看：输出结果里包含的图片（本地 artifacts / downloadPath）汇总到输出后边的格子区
function ensureGallery(outputEl) {
  if (outputEl && !outputEl.querySelector("#image-gallery")) {
    const g = document.createElement("div");
    g.id = "image-gallery";
    g.className = "image-gallery hidden";
    outputEl.appendChild(g);
  }
}

function collectImagesFromResult(result) {
  const found = [];
  const seen = new Set();
  const walk = (v) => {
    if (typeof v === "string") {
      const s = v.trim();
      // 跳过日志/URL 等非文件名字符串（含空格或带协议头的跳过）
      if (!s || /\s/.test(s) || s.indexOf("://") >= 0) return;
      let url = null, name = null;
      if (s.indexOf("/aibridge-self/artifacts/") === 0) {
        url = resolveImageUrl(s, null, null);
        name = decodeURIComponent(s.split("/").pop());
      } else if (state.device.type === "editor" && /\.(png|jpe?g|gif)$/i.test(s)) {
        // 裸文件名仅 Editor 模式解析为本地产物（Player/中继的文件在设备/服务器上）
        name = s.split("/").pop();
        url = "/api/artifacts/" + encodeURIComponent(name);
      }
      if (url && !seen.has(url)) { seen.add(url); found.push({ url, name }); }
      return;
    }
    if (v && typeof v === "object") {
      for (const k in v) walk(v[k]);
    }
  };
  if (result && result.data !== undefined && result.data !== null) walk(result.data);
  return found;
}

async function renderImageGallery(outputEl, result) {
  const gallery = outputEl ? outputEl.querySelector("#image-gallery") : null;
  if (!gallery) return;
  const images = collectImagesFromResult(result);
  if (!images.length) {
    gallery.classList.add("hidden");
    gallery.innerHTML = "";
    return;
  }
  gallery.classList.remove("hidden");
  gallery.innerHTML = '<div class="gallery-title">图片（' + images.length + "）</div>";
  const grid = document.createElement("div");
  grid.className = "gallery-grid";
  images.forEach(item => {
    const cell = document.createElement("div");
    cell.className = "gallery-item";
    const img = document.createElement("img");
    img.className = "gallery-thumb";
    img.src = item.url;
    img.alt = item.name;
    img.title = "点击放大";
    img.addEventListener("click", () => openLightbox(item.url, item.name));
    // 中继产物上传可能晚于结果返回，加载失败自动重试几次
    let retries = 3;
    img.addEventListener("error", () => {
      if (retries-- > 0) {
        setTimeout(() => { img.src = item.url + (item.url.indexOf("?") >= 0 ? "&" : "?") + "_retry=" + (3 - retries); }, 1500);
        return;
      }
      cell.classList.add("hidden");
    });
    const meta = document.createElement("div");
    meta.className = "gallery-meta";
    meta.innerHTML = '<div class="gallery-name" title="' + escapeHtml(item.name) + '">' + escapeHtml(item.name) + '</div><div class="gallery-time"></div>';
    cell.appendChild(img);
    cell.appendChild(meta);
    grid.appendChild(cell);
    // Editor 本地文件：补充修改时间
    if (item.url.indexOf("/api/artifacts/") === 0) {
      fetch("/api/artifacts/info?file=" + encodeURIComponent(item.name)).then(r => r.json()).then(info => {
        if (info && info.ok && info.modifiedUtc) {
          const t = meta.querySelector(".gallery-time");
          if (t) t.textContent = formatArtifactTime(info.modifiedUtc);
        }
      }).catch(() => {});
    }
  });
  gallery.appendChild(grid);
}

function formatArtifactTime(utcIso) {
  const d = new Date(utcIso);
  if (isNaN(d.getTime())) return String(utcIso);
  const p = n => String(n).padStart(2, "0");
  return d.getFullYear() + "-" + p(d.getMonth() + 1) + "-" + p(d.getDate()) + " " + p(d.getHours()) + ":" + p(d.getMinutes()) + ":" + p(d.getSeconds());
}

// 点击截图放大查看（lightbox）
function openLightbox(src, alt) {
  let overlay = document.getElementById("lightbox-overlay");
  if (!overlay) {
    overlay = document.createElement("div");
    overlay.id = "lightbox-overlay";
    overlay.className = "lightbox-overlay hidden";
    overlay.innerHTML = '<span class="lightbox-close">✕</span><img class="lightbox-img" alt="">';
    overlay.addEventListener("click", closeLightbox);
    document.body.appendChild(overlay);
    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape") closeLightbox();
    });
  }
  const img = overlay.querySelector(".lightbox-img");
  img.src = src;
  img.alt = alt || "screenshot";
  overlay.classList.remove("hidden");
}

/* ---------- 运行历史（仅内存） ---------- */
function deviceLabel() {
  if (state.device.type === "relay") return "中继 · " + (state.device.deviceId || "");
  if (state.device.type === "player") return "Player";
  return "Editor";
}

function pushHistory(type, success, result, error, durationMs) {
  state.history.unshift({
    time: new Date().toLocaleTimeString("zh-CN", { hour12: false }),
    type,
    device: deviceLabel(),
    success,
    result,
    error,
    durationMs,
  });
  if (state.history.length > 200) state.history.pop();
}

function renderHistory() {
  const list = document.getElementById("history-list");
  if (!list) return;
  list.innerHTML = "";
  if (!state.history.length) {
    list.innerHTML = '<div class="placeholder">暂无运行记录</div>';
    return;
  }
  state.history.forEach(item => {
    const row = document.createElement("div");
    row.className = "history-item";
    const statusCls = item.success ? "ok" : (item.error ? "err" : "skip");
    const statusText = item.success ? "成功" : (item.error ? "失败" : "取消");
    row.innerHTML =
      '<div class="history-head">' +
      '<span class="history-time">' + escapeHtml(item.time) + "</span>" +
      '<span class="history-name" title="' + escapeHtml(item.type) + '">' + escapeHtml(item.type) + "</span>" +
      '<span class="history-device">' + escapeHtml(item.device || "") + "</span>" +
      '<span class="history-status ' + statusCls + '">' + statusText + "</span>" +
      '<span class="history-duration">' + item.durationMs + " ms</span>" +
      "</div>" +
      '<div class="history-body"></div>';
    row.addEventListener("click", () => {
      const expanded = row.classList.toggle("expanded");
      const body = row.querySelector(".history-body");
      if (expanded && !body.childElementCount) {
        if (item.result) {
          const card = createResultCard();
          renderResultInto(card, item.result, item.durationMs);
          body.appendChild(card);
          ensureGallery(body);
          renderImageGallery(body, item.result);
        } else if (item.error) {
          const err = document.createElement("div");
          err.className = "result-error";
          err.textContent = item.error;
          body.appendChild(err);
        }
      }
    });
    list.appendChild(row);
  });
}

function openHistory() {
  renderHistory();
  showView("view-history");
}


function closeLightbox() {
  const overlay = document.getElementById("lightbox-overlay");
  if (overlay) overlay.classList.add("hidden");
}


function findShotFields(dataObj) {
  // 截图结果字段：Editor 扁平（data.filename），Player/中继转发多包一层（data.result.downloadPath）
  let cur = dataObj;
  for (let i = 0; i < 3 && cur && typeof cur === "object"; i++) {
    const hasDp = typeof cur.downloadPath === "string" && cur.downloadPath.length;
    const hasFn = typeof cur.filename === "string" && cur.filename.length;
    if (hasDp || hasFn) return { downloadPath: cur.downloadPath, filename: cur.filename };
    cur = cur.result;
  }
  return null;
}

function resolveImageUrl(downloadPath, filename, data) {
  if (typeof downloadPath === "string" && downloadPath.indexOf("/aibridge-self/artifacts/") === 0) {
    // Player 产物：局域网直连；中继设备经服务器代理（img 无 CORS 限制）
    if (state.device.type === "relay" && state.device.serverUrl) {
      const name = decodeURIComponent(downloadPath.split("/").pop());
      return "/api/relay/artifact?server=" + encodeURIComponent(state.device.serverUrl.replace(/\/+$/, "")) + "&file=" + encodeURIComponent(name);
    }
    if (state.device.type === "player" && state.device.url) {
      return state.device.url.replace(/\/+$/, "") + downloadPath;
    }
    return null;
  }
  // Editor 本地产物：经本地 API 读取
  const name = filename || decodeURIComponent(String(downloadPath || "").split("/").pop());
  return "/api/artifacts/" + encodeURIComponent(name);
}

/* ---------- CodeExecute 执行（右侧面板内） ---------- */
function syncGutter() {
  const input = document.getElementById("code-input");
  const gutter = document.getElementById("editor-gutter");
  const lines = input.value.split("\n").length;
  let html = "";
  for (let i = 1; i <= lines; i++) html += "<div>" + i + "</div>";
  gutter.innerHTML = html;
  gutter.scrollTop = input.scrollTop;
}

async function runCodeExecute() {
  if (state.executing) return;

  const input = document.getElementById("code-input");
  const code = input.value.trim();
  if (!code) {
    showCodeStatus("请输入代码", true);
    return;
  }

  const params = { code };
  const file = document.getElementById("code-file").value.trim();
  if (file) params.file = file;

  const timeout = parseInt(document.getElementById("code-timeout").value, 10) || 30000;

  // Player 设备：注入 url；中继设备：注入 relay 参数
  if (state.device.type === "player") {
    params.url = state.device.url;
  }
  const relay = relayTarget();
  if (relay) {
    params.relayServer = relay.serverUrl;
    params.relayDevice = relay.deviceId;
    params.relayPassword = relay.password;
  }

  await runExecution("CodeExecuteCommand_Execute", params, Math.max(timeout, 10000), "code-output");
}

function showCodeStatus(text, isError) {
  const el = document.getElementById("code-status");
  if (!el) return;
  el.textContent = text;
  el.style.color = isError ? "var(--error)" : "var(--text-faint)";
}

/* ---------- 头部徽标 ---------- */
function updateDeviceBadges() {
  const isPlayer = state.device.type === "player";
  const isRelay = state.device.type === "relay";
  const label = isPlayer
    ? "Player · " + (state.device.url || "")
    : isRelay
      ? "中继 · " + (state.device.deviceId || "")
      : "Editor";

  const consoleBadge = document.getElementById("console-device-badge");
  consoleBadge.className = "badge " + (isRelay ? "relay" : (isPlayer ? "player" : "editor"));
  consoleBadge.textContent = label;
}

/* ---------- 初始化 ---------- */
function init() {
  loadState();
  initDeviceSelect();

  document.getElementById("btn-back-device").addEventListener("click", () => {
    showView("view-device-select");
  });
  document.getElementById("btn-history").addEventListener("click", openHistory);
  document.getElementById("btn-back-console").addEventListener("click", () => {
    showView("view-console");
  });
  document.getElementById("command-search").addEventListener("input", renderCommandTree);

  showView("view-device-select");
}

document.addEventListener("DOMContentLoaded", init);
