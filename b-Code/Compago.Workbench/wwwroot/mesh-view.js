"use strict";

const meshVertexShader = `#version 300 es
in vec3 position;
in vec3 normal;
uniform vec3 right;
uniform vec3 up;
uniform vec3 eye;
uniform vec2 scale;
out vec3 facing;
void main() {
  float depth = dot(position, eye);
  vec2 plane = vec2(dot(position, right), dot(position, up));
  gl_Position = vec4(plane * scale, -0.45 * depth, 1.0 - 0.19 * depth);
  facing = normal;
}`;

const meshFragmentShader = `#version 300 es
precision highp float;
uniform vec3 light;
uniform vec3 eye;
in vec3 facing;
out vec4 pixel;
void main() {
  vec3 n = normalize(facing);
  float diffuse = max(dot(n, light), 0.0);
  float sheen = pow(max(dot(n, normalize(light + eye)), 0.0), 20.0);
  pixel = vec4(vec3(0.50, 0.59, 0.69) * (0.48 + 0.53 * diffuse) + 0.17 * sheen, 1.0);
}`;

const meshClamp = (value, min, max) => Math.max(min, Math.min(max, value));

function readStl(binary) {
  if (binary.byteLength < 84) throw new Error("模型网格文件不完整。");
  const data = new DataView(binary);
  const triangles = data.getUint32(80, true);
  if (triangles === 0 || triangles > 2_000_000 || 84 + triangles * 50 !== data.byteLength)
    throw new Error("模型网格格式不正确。");

  const vertices = new Float32Array(triangles * 18);
  const minimum = [Infinity, Infinity, Infinity];
  const maximum = [-Infinity, -Infinity, -Infinity];
  for (let index = 0; index < triangles; index++) {
    const offset = 84 + index * 50;
    for (let corner = 0; corner < 3; corner++) {
      const target = index * 18 + corner * 6;
      for (let axis = 0; axis < 3; axis++) {
        const value = data.getFloat32(offset + 12 + corner * 12 + axis * 4, true);
        const normal = data.getFloat32(offset + axis * 4, true);
        if (!Number.isFinite(value) || !Number.isFinite(normal)) throw new Error("模型网格含有无效坐标。");
        vertices[target + axis] = value;
        vertices[target + 3 + axis] = normal;
        minimum[axis] = Math.min(minimum[axis], value);
        maximum[axis] = Math.max(maximum[axis], value);
      }
    }
  }
  const center = minimum.map((low, axis) => (low + maximum[axis]) / 2);
  const radius = Math.hypot(...minimum.map((low, axis) => (maximum[axis] - low) / 2));
  if (!(radius > 0)) throw new Error("模型网格没有有效尺寸。");
  for (let offset = 0; offset < vertices.length; offset += 6) {
    for (let axis = 0; axis < 3; axis++) vertices[offset + axis] = (vertices[offset + axis] - center[axis]) / radius;
  }
  return { vertices, triangles };
}

class MeshView {
  constructor(canvas) {
    this.canvas = canvas;
    this.gl = canvas.getContext("webgl2", { alpha: false, antialias: true });
    this.context = this.gl ? null : canvas.getContext("2d");
    if (!this.gl && !this.context) throw new Error("浏览器无法启动三维预览。");
    if (this.gl) this.initializeGl();
    this.reset();
    new ResizeObserver(() => this.requestDraw()).observe(canvas);

    let drag;
    canvas.addEventListener("pointerdown", event => {
      if (!event.isPrimary || event.button !== 0) return;
      canvas.setPointerCapture(event.pointerId);
      drag = { pointer: event.pointerId, x: event.clientX, y: event.clientY };
      canvas.dataset.dragging = "";
    });
    canvas.addEventListener("pointermove", event => {
      if (drag?.pointer !== event.pointerId) return;
      this.orbit((event.clientX - drag.x) * 0.007, (event.clientY - drag.y) * 0.007);
      drag.x = event.clientX;
      drag.y = event.clientY;
    });
    canvas.addEventListener("lostpointercapture", () => {
      drag = null;
      delete canvas.dataset.dragging;
    });
    canvas.addEventListener("wheel", event => {
      event.preventDefault();
      const pixels = event.deltaY * (event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? canvas.clientHeight : 1);
      this.scale(Math.exp(-pixels * 0.0012));
    }, { passive: false });
    canvas.addEventListener("dblclick", () => this.reset());
    canvas.addEventListener("keydown", event => {
      switch (event.key) {
        case "ArrowLeft": this.orbit(-0.12, 0); break;
        case "ArrowRight": this.orbit(0.12, 0); break;
        case "ArrowUp": this.orbit(0, -0.12); break;
        case "ArrowDown": this.orbit(0, 0.12); break;
        case "+": case "=": this.scale(1.13); break;
        case "-": this.scale(1 / 1.13); break;
        case "Home": this.reset(); break;
        default: return;
      }
      event.preventDefault();
    });
  }

  initializeGl() {
    const gl = this.gl;
    const program = gl.createProgram();
    for (const [kind, source] of [[gl.VERTEX_SHADER, meshVertexShader], [gl.FRAGMENT_SHADER, meshFragmentShader]]) {
      const shader = gl.createShader(kind);
      gl.shaderSource(shader, source);
      gl.compileShader(shader);
      if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error("三维着色器无法编译。");
      gl.attachShader(program, shader);
      gl.deleteShader(shader);
    }
    gl.linkProgram(program);
    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error("三维着色器无法初始化。");
    gl.useProgram(program);
    const array = gl.createVertexArray();
    gl.bindVertexArray(array);
    this.buffer = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, this.buffer);
    for (const [name, offset] of [["position", 0], ["normal", 12]]) {
      const index = gl.getAttribLocation(program, name);
      gl.enableVertexAttribArray(index);
      gl.vertexAttribPointer(index, 3, gl.FLOAT, false, 24, offset);
    }
    this.uniforms = Object.fromEntries(["right", "up", "eye", "scale", "light"].map(name =>
      [name, gl.getUniformLocation(program, name)]));
    gl.enable(gl.DEPTH_TEST);
    gl.enable(gl.CULL_FACE);
    gl.clearColor(0.9804, 0.9804, 0.9804, 1);
  }

  load(binary, reset) {
    const mesh = readStl(binary);
    if (this.gl) {
      this.gl.bindBuffer(this.gl.ARRAY_BUFFER, this.buffer);
      this.gl.bufferData(this.gl.ARRAY_BUFFER, mesh.vertices, this.gl.STATIC_DRAW);
    } else {
      this.vertices = mesh.vertices;
    }
    this.triangles = mesh.triangles;
    this.canvas.dataset.triangles = String(mesh.triangles);
    if (reset) this.reset();
    else this.requestDraw();
  }

  reset() {
    this.yaw = -1.09;
    this.pitch = 0.53;
    this.zoom = 0.94;
    this.requestDraw();
  }

  orbit(x, y) {
    this.yaw -= x;
    this.pitch = meshClamp(this.pitch + y, -1.53, 1.53);
    this.requestDraw();
  }

  scale(amount) {
    this.zoom = meshClamp(this.zoom * amount, 0.25, 8);
    this.requestDraw();
  }

  requestDraw() {
    if (this.frame) return;
    this.frame = requestAnimationFrame(() => {
      this.frame = null;
      this.draw();
    });
  }

  draw() {
    const canvas = this.canvas;
    if (!this.triangles || canvas.clientWidth === 0 || canvas.clientHeight === 0) return;
    const dpr = Math.min(2, window.devicePixelRatio || 1);
    const width = Math.max(1, Math.round(canvas.clientWidth * dpr));
    const height = Math.max(1, Math.round(canvas.clientHeight * dpr));
    if (canvas.width !== width || canvas.height !== height) {
      canvas.width = width;
      canvas.height = height;
    }
    const [sinYaw, cosYaw] = [Math.sin(this.yaw), Math.cos(this.yaw)];
    const [sinPitch, cosPitch] = [Math.sin(this.pitch), Math.cos(this.pitch)];
    const right = [-sinYaw, cosYaw, 0];
    const up = [-cosYaw * sinPitch, -sinYaw * sinPitch, cosPitch];
    const eye = [cosYaw * cosPitch, sinYaw * cosPitch, sinPitch];
    const light = eye.map((value, index) => value * 0.7 + up[index] * 0.58 - right[index] * 0.23);
    const minimum = Math.min(width, height);
    const scale = [this.zoom * minimum / width, this.zoom * minimum / height];
    if (this.gl) {
      const gl = this.gl;
      gl.viewport(0, 0, width, height);
      gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
      gl.uniform3fv(this.uniforms.right, right);
      gl.uniform3fv(this.uniforms.up, up);
      gl.uniform3fv(this.uniforms.eye, eye);
      gl.uniform3fv(this.uniforms.light, light);
      gl.uniform2fv(this.uniforms.scale, scale);
      gl.drawArrays(gl.TRIANGLES, 0, 3 * this.triangles);
    } else {
      this.drawCanvas({ width, height, right, up, eye, light, scale });
    }
  }

  drawCanvas({ width, height, right, up, eye, light, scale }) {
    const ctx = this.context;
    const data = this.vertices;
    const faces = [];
    const vectorDot = (offset, direction) =>
      data[offset] * direction[0] + data[offset + 1] * direction[1] + data[offset + 2] * direction[2];
    for (let index = 0; index < data.length; index += 18) {
      if (vectorDot(index + 3, eye) <= 0) continue;
      const depth = vectorDot(index, eye) + vectorDot(index + 6, eye) + vectorDot(index + 12, eye);
      faces.push({ index, depth });
    }
    faces.sort((a, b) => a.depth - b.depth);
    ctx.clearRect(0, 0, width, height);
    for (const { index } of faces) {
      const tone = 0.48 + 0.53 * Math.max(vectorDot(index + 3, light), 0);
      ctx.fillStyle = "rgb(" + [128, 150, 176].map(value => Math.round(value * tone)).join(",") + ")";
      ctx.beginPath();
      for (let corner = 0; corner < 3; corner++) {
        const offset = index + corner * 6;
        const factor = 1 / (1 - 0.19 * vectorDot(offset, eye));
        const x = (1 + vectorDot(offset, right) * scale[0] * factor) * width / 2;
        const y = (1 - vectorDot(offset, up) * scale[1] * factor) * height / 2;
        if (corner === 0) ctx.moveTo(x, y);
        else ctx.lineTo(x, y);
      }
      ctx.fill();
    }
  }
}
