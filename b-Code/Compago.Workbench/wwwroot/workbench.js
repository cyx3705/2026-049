"use strict";

const el = id => document.getElementById(id);
const controls = Object.fromEntries([
  "bench", "splitter", "reload", "editor", "highlight", "gutter", "cursor",
  "save-status", "render-status", "category", "model", "fields", "extra-fields",
  "more-parameters", "render", "render-image", "console", "log",
].map(id => [id, el(id)]));
const labels = {
  fixed_bay: "定格长", proportional: "定比例", countersunk: "锥形沉头", cap: "圆柱头",
  eu: "欧标", gb: "国标", true: "显示", false: "隐藏",
  plain: "通丝", mounted: "装机",
};
let presets = [];
let selected;
let source;
let revision;
let viewport;
let renderedModel;
let generating = false;
let queued = false;
let renderRequest;
let saving = false;
let switching = false;
let conflict = false;
let checking = false;
let lastLoad = 0;
let highlightFrame;
let saveTimer;
let renderTimer;
let lastParameters = 0;
let fieldSchema = "";
const selectionKey = "compago-workbench-command";

async function api(path, options) {
  const response = await fetch("/api/" + path, options);
  const payload = await response.json().catch(() => ({}));
  if (!response.ok) {
    const error = new Error(payload.error || "请求失败 (" + response.status + ")");
    error.log = payload.log;
    error.status = response.status;
    throw error;
  }
  return payload;
}

function writeRequest(method, data) {
  return {
    method,
    headers: { "Content-Type": "application/json", "X-Compago-Workbench": "1" },
    body: JSON.stringify(data),
  };
}

function status(element, message, error = false) {
  element.textContent = message;
  element.classList.toggle("error", error);
}

function renderStatus(message, error = false) {
  status(controls["render-status"], message, error);
  controls["render-status"].hidden = !message;
}

const normalize = value => value.replace(/\r\n/g, "\n");
const dirty = () => source && controls.editor.value !== normalize(source.content);
const sourcePath = name => "source/" + encodeURIComponent(name);

function setOptions(select, values, selected) {
  select.replaceChildren(...values.map(value => new Option(value.label, value.id)));
  if (values.some(value => value.id === selected)) select.value = selected;
}

function showSelection(preset) {
  controls.category.value = preset.category;
  setOptions(controls.model, presets.filter(model => model.category === preset.category)
    .map(model => ({ id: model.id, label: model.title })), preset.id);
}

async function selectPreset(preset) {
  if (!preset || preset === selected || switching) return;
  switching = true;
  controls.category.disabled = controls.model.disabled = true;
  showSelection(preset);
  try {
    if (!await openFile(preset.source)) {
      if (selected) showSelection(selected);
      return;
    }
    selected = preset;
    localStorage.setItem(selectionKey, preset.id);
    renderRequest?.abort();
    queued = false;
    clearTimeout(renderTimer);
    controls.render.hidden = controls["render-image"].hidden = true;
    controls.console.hidden = true;
    controls["more-parameters"].open = false;
    renderFields([]);
    renderStatus("正在读取指令参数…");
    if (await refreshParameters(preset, false)) requestRender();
  } finally {
    switching = false;
    controls.category.disabled = controls.model.disabled = false;
  }
}

function cursor() {
  const text = controls.editor.value.slice(0, controls.editor.selectionStart);
  controls.cursor.textContent = "Ln " + text.split("\n").length + ", Col " + (text.length - text.lastIndexOf("\n"));
}

const escapeHtml = value => value.replace(/[&<>]/g, character => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;" })[character]);
const tokenPattern = /\/\/[^\n]*|\/\*[\s\S]*?\*\/|(?:\$@|@\$|\$|@)?"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*'|\b(?:namespace|internal|public|private|static|sealed|class|record|struct|readonly|const|using|return|new|var|double|int|string|bool|if|else|for|foreach|while|in|switch|throw|try|catch|async|await|void|true|false|null)\b|\b\d+(?:\.\d+)?\b/g;

function refreshHighlight() {
  const text = controls.editor.value;
  let start = 0;
  let html = "";
  for (const token of text.matchAll(tokenPattern)) {
    html += escapeHtml(text.slice(start, token.index));
    const value = token[0];
    const kind = value.startsWith("/") ? "comment" :
      /^[$@"']/.test(value) ? "string" : /^\d/.test(value) ? "number" : "keyword";
    html += '<span class="token-' + kind + '">' + escapeHtml(value) + "</span>";
    start = token.index + value.length;
  }
  controls.highlight.innerHTML = html + escapeHtml(text.slice(start)) + "\n";
  controls.gutter.textContent = Array.from({ length: text.split("\n").length }, (_, index) => index + 1).join("\n") + "\n";
  scrollCode();
}

function scrollCode() {
  controls.highlight.scrollTop = controls.editor.scrollTop;
  controls.highlight.scrollLeft = controls.editor.scrollLeft;
  controls.gutter.scrollTop = controls.editor.scrollTop;
}

function edited(autoSave = false) {
  if (highlightFrame) cancelAnimationFrame(highlightFrame);
  highlightFrame = requestAnimationFrame(refreshHighlight);
  if (!conflict) status(controls["save-status"], dirty() ? "等待自动保存" : "文件已保存");
  cursor();
  if (autoSave && dirty() && !conflict) scheduleSave();
}

async function openFile(name, discard = false) {
  if (!name || saving || (!discard && dirty() && !(await save()))) return false;
  clearTimeout(saveTimer);
  const load = ++lastLoad;
  controls.editor.disabled = true;
  try {
    const next = await api(sourcePath(name));
    if (load !== lastLoad) return false;
    source = next;
    conflict = false;
    controls.reload.hidden = true;
    controls.editor.value = next.content;
    controls.editor.disabled = false;
    controls.editor.setSelectionRange(0, 0);
    controls.editor.scrollTop = controls.editor.scrollLeft = 0;
    edited();
    return true;
  } catch (error) {
    if (load === lastLoad) {
      controls.editor.disabled = !source;
      status(controls["save-status"], error.message, true);
    }
    return false;
  }
}

function scheduleSave() {
  clearTimeout(saveTimer);
  saveTimer = setTimeout(save, 950);
}

async function save() {
  clearTimeout(saveTimer);
  if (saving || conflict) return false;
  if (!dirty()) return true;
  saving = true;
  const doc = source;
  let accepted = false;
  status(controls["save-status"], "正在保存…");
  try {
    const updated = await api(sourcePath(doc.name), writeRequest("PUT", {
      content: controls.editor.value, version: doc.version,
    }));
    if (source === doc) source = updated;
    accepted = true;
    revision = (await api("state")).revision;
    status(controls["save-status"], "已自动保存");
    if (!dirty() && selected && !switching) void updatePreview(selected);
    return true;
  } catch (error) {
    if (error.status === 409) {
      conflict = true;
      controls.reload.hidden = false;
    }
    status(controls["save-status"], error.message, true);
    return false;
  } finally {
    saving = false;
    if (accepted && dirty()) scheduleSave();
  }
}

const fieldInputs = () => [controls.fields, controls["extra-fields"]]
  .flatMap(container => [...container.querySelectorAll("input,select")]);

function renderFields(fields, preserve = false) {
  const schema = JSON.stringify(fields);
  if (preserve && fieldSchema === schema) return;
  fieldSchema = schema;
  const previous = preserve ? new Map(fieldInputs().map(input => [input.name, input.value])) : new Map();
  const basic = [];
  const advanced = [];
  for (const field of fields) {
    const label = document.createElement("label");
    label.className = "control";
    label.dataset.mode = field.mode || "";
    label.title = field.description;
    const title = document.createElement("span");
    title.textContent = field.label;
    const input = document.createElement(field.options ? "select" : "input");
    input.name = field.id;
    input.required = field.required;
    const value = previous.get(field.id) ?? field.value;
    if (field.options) {
      const closedLabels = { auto: "自动", true: "闭环", false: "开口" };
      const options = field.options.map(id => ({ id, label: (field.id === "closed" ? closedLabels[id] : null) || labels[id] || id }));
      if (!field.required) options.unshift({ id: "", label: "省略" });
      setOptions(input, options, options.some(option => option.id === value) ? value : field.value);
    } else {
      input.type = field.numeric ? "number" : "text";
      if (field.numeric) input.step = field.integer ? "1" : "any";
      input.value = value;
    }
    input.addEventListener("input", event => {
      if (event.isComposing) return;
      updateMode();
      clearTimeout(renderTimer);
      renderTimer = setTimeout(requestRender, 400);
    });
    label.append(title, input);
    (field.advanced ? advanced : basic).push(label);
  }
  controls.fields.replaceChildren(...basic);
  controls["extra-fields"].replaceChildren(...advanced);
  controls["more-parameters"].hidden = advanced.length === 0;
  updateMode();
}

function updateMode() {
  const mode = controls.fields.querySelector('[name="mode"]')?.value;
  for (const row of [...controls.fields.children, ...controls["extra-fields"].children]) {
    row.hidden = Boolean(row.dataset.mode && row.dataset.mode !== mode);
  }
}

function previewError(error) {
  renderStatus(error.message, true);
  controls.log.textContent = error.log || error.message;
  controls.console.hidden = false;
  controls.console.open = true;
}

async function refreshParameters(preset, preserve) {
  const attempt = ++lastParameters;
  try {
    const fields = await api("parameters/" + encodeURIComponent(preset.id));
    if (attempt !== lastParameters || preset !== selected) return false;
    renderFields(fields, preserve);
    return true;
  } catch (error) {
    if (attempt === lastParameters && preset === selected) previewError(error);
    return false;
  }
}

async function updatePreview(preset) {
  if (await refreshParameters(preset, true) && preset === selected && !switching)
    requestRender();
}

function requestRender() {
  clearTimeout(renderTimer);
  queued = true;
  if (!generating) void generate();
}

async function generate() {
  generating = true;
  while (queued && selected) {
    queued = false;
    const preset = selected;
    const inputs = fieldInputs().filter(input => !input.parentElement.hidden);
    if (inputs.some(input => input.required && !input.value.trim())) {
      renderStatus("补全参数后自动刷新");
      continue;
    }
    const values = Object.fromEntries(inputs.map(input => [input.name, input.value]));
    const request = new AbortController();
    renderRequest = request;
    renderStatus("正在生成…");
    try {
      const reply = await api("generate", {
        ...writeRequest("POST", { model: preset.id, values }), signal: request.signal,
      });
      if (request.signal.aborted || selected !== preset) continue;
      const path = "/api/output/" + reply.id + "/" + reply.preview;
      if (reply.preview === "views.png") {
        const image = controls["render-image"];
        image.src = path;
        await image.decode();
        if (request.signal.aborted || selected !== preset) continue;
        controls.render.hidden = true;
        image.hidden = false;
      } else {
        const mesh = await fetch(path, { signal: request.signal });
        if (!mesh.ok) throw new Error("无法加载三维模型。");
        const data = await mesh.arrayBuffer();
        if (request.signal.aborted || selected !== preset) continue;
        viewport.load(data, preset.id !== renderedModel);
        controls["render-image"].hidden = true;
        controls.render.hidden = false;
        viewport.requestDraw();
      }
      renderedModel = preset.id;
      controls.log.textContent = reply.log;
      controls.console.hidden = true;
      controls.console.open = false;
      renderStatus("");
    } catch (error) {
      if (!request.signal.aborted && selected === preset) previewError(error);
    } finally {
      if (renderRequest === request) renderRequest = undefined;
    }
  }
  generating = false;
}

async function checkWorkspace() {
  if (checking || saving || switching) return;
  checking = true;
  try {
    const state = await api("state");
    if (revision === state.revision) return;
    revision = state.revision;
    const currentSource = source;
    if (currentSource && !dirty()) {
      const current = await api(sourcePath(currentSource.name));
      if (!switching && source === currentSource && current.version !== source.version && !dirty())
        await openFile(current.name);
    }
    if (selected && !switching) await updatePreview(selected);
  } catch (error) {
    status(controls["save-status"], error.message, true);
  } finally {
    checking = false;
  }
}

controls.reload.addEventListener("click", () => {
  if (source && confirm("重新读取文件并放弃当前未保存的修改？")) void openFile(source.name, true);
});
controls.editor.addEventListener("input", event => edited(!event.isComposing));
controls.editor.addEventListener("compositionstart", () => clearTimeout(saveTimer));
controls.editor.addEventListener("compositionend", () => edited(true));
controls.editor.addEventListener("scroll", scrollCode);
controls.editor.addEventListener("select", cursor);
controls.editor.addEventListener("keyup", cursor);
controls.editor.addEventListener("click", cursor);
controls.editor.addEventListener("keydown", event => {
  if (event.key !== "Tab" || event.shiftKey) return;
  event.preventDefault();
  controls.editor.setRangeText("    ", controls.editor.selectionStart, controls.editor.selectionEnd, "end");
  edited(true);
});
document.addEventListener("keydown", event => {
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "s") {
    event.preventDefault();
    void save();
  }
});
controls.category.addEventListener("change", () =>
  void selectPreset(presets.find(preset => preset.category === controls.category.value)));
controls.model.addEventListener("change", () =>
  void selectPreset(presets.find(preset => preset.id === controls.model.value)));
window.addEventListener("beforeunload", event => {
  if (!dirty()) return;
  event.preventDefault();
  event.returnValue = true;
});

function initializeSplitter() {
  const handle = controls.splitter;
  const storageKey = "compago-workbench-preview-ratio";
  const saved = Number(localStorage.getItem(storageKey));
  let ratio = saved > 0 && saved < 1 ? saved : 0.58;
  let pointer = null;

  function resize(position, remember = false) {
    const height = controls.bench.clientHeight - 1;
    if (height <= 0) return;
    const minimum = Math.min(185, height * 0.48);
    const maximum = height - Math.min(116, height * 0.35);
    const top = Math.min(maximum, Math.max(minimum, position));
    ratio = top / height;
    controls.bench.style.setProperty("--preview-height", top + "px");
    handle.setAttribute("aria-valuemin", String(Math.round(minimum / height * 100)));
    handle.setAttribute("aria-valuemax", String(Math.round(maximum / height * 100)));
    handle.setAttribute("aria-valuenow", String(Math.round(ratio * 100)));
    if (remember) localStorage.setItem(storageKey, String(ratio));
  }

  handle.addEventListener("pointerdown", event => {
    if (!event.isPrimary || event.button !== 0 || pointer !== null) return;
    event.preventDefault();
    pointer = event.pointerId;
    handle.setPointerCapture(pointer);
    controls.bench.dataset.resizing = "";
  });
  handle.addEventListener("pointermove", event => {
    if (event.pointerId === pointer) resize(event.clientY - controls.bench.getBoundingClientRect().top);
  });
  handle.addEventListener("lostpointercapture", () => {
    pointer = null;
    delete controls.bench.dataset.resizing;
    localStorage.setItem(storageKey, String(ratio));
  });
  handle.addEventListener("keydown", event => {
    const top = (controls.bench.clientHeight - 1) * ratio;
    const positions = { ArrowUp: top - 20, ArrowDown: top + 20, Home: 0, End: controls.bench.clientHeight };
    if (!Object.hasOwn(positions, event.key)) return;
    event.preventDefault();
    resize(positions[event.key], true);
  });
  window.addEventListener("resize", () => resize((controls.bench.clientHeight - 1) * ratio));
  resize((controls.bench.clientHeight - 1) * ratio);
}

async function initialize() {
  initializeSplitter();
  try {
    viewport = new MeshView(controls.render);
    const [catalog, state] = await Promise.all([api("catalog"), api("state")]);
    presets = catalog;
    revision = state.revision;
    const categories = [...new Set(presets.map(preset => preset.category))];
    setOptions(controls.category, categories.map(category => ({ id: category, label: category })));
    const saved = localStorage.getItem(selectionKey);
    await selectPreset(presets.find(preset => preset.id === saved)
      ?? presets.find(preset => preset.id === "compago.profile.aluminum") ?? presets[0]);
    setInterval(checkWorkspace, 1400);
  } catch (error) {
    renderStatus(error.message, true);
  }
}
void initialize();
