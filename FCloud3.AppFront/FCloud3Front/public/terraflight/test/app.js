import * as THREE from '../vendor/three.module.js';

/* TERRAFLIGHT — a terrain-driven flight experiment */

const $ = (id) => document.getElementById(id);

const CELL = 220;
const HEIGHT_UNIT = 26;
const SEA_LEVEL = -2.2;
const MAX_ROWS = 32;
const MAX_COLS = 32;
const MAX_HEIGHT = 24;
const REST_OFFSET = 1.7; // 地面时机身相对地面的高度（起落架放下）
const ROTATION_SPEED = 42; // m/s，超过后拉杆可抬轮离地
const WORLD_UP = new THREE.Vector3(0, 1, 0);

const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
const damp = (current, target, lambda, dt) => THREE.MathUtils.lerp(current, target, 1 - Math.exp(-lambda * dt));

const ui = {
  canvas: $('world'),
  intro: $('intro'),
  startBtn: $('startBtn'),
  editorPanel: $('editorPanel'),
  editorBtn: $('editorBtn'),
  editorClose: $('editorClose'),
  panelScrim: $('panelScrim'),
  terrainInput: $('terrainInput'),
  applyBtn: $('applyBtn'),
  exportBtn: $('exportBtn'),
  importBtn: $('importBtn'),
  terrainFileInput: $('terrainFileInput'),
  timeSlider: $('timeSlider'),
  timeVal: $('timeVal'),
  timeChips: $('timeChips'),
  seasonSeg: $('seasonSeg'),
  weatherSeg: $('weatherSeg'),
  editorMsg: $('editorMsg'),
  fieldMeta: $('fieldMeta'),
  maxHeightMeta: $('maxHeightMeta'),
  presets: $('presets'),
  miniDims: $('miniDims'),
  minimap: $('minimap'),
  compassWrap: $('compassWrap'),
  compassTrack: $('compassTrack'),
  headingVal: $('headingVal'),
  speedVal: $('speedVal'),
  speedSub: $('speedSub'),
  speedBar: $('speedBar'),
  altVal: $('altVal'),
  altSub: $('altSub'),
  altBar: $('altBar'),
  aglVal: $('aglVal'),
  aglM: $('aglM'),
  vsVal: $('vsVal'),
  vsMs: $('vsMs'),
  gsVal: $('gsVal'),
  throttleBar: $('throttleBar'),
  throttleVal: $('throttleVal'),
  camMode: $('camMode'),
  horizon: $('horizon'),
  warn: $('warn'),
  pauseBtn: $('pauseBtn'),
  pauseBadge: $('pauseBadge'),
  cameraBtn: $('cameraBtn'),
  resetBtn: $('resetBtn'),
  gearBtn: $('gearBtn'),
  gearVal: $('gearVal'),
  phaseHint: $('phaseHint'),
  toast: $('toast'),
  crashOverlay: $('crashOverlay'),
  crashReason: $('crashReason'),
  crashReset: $('crashReset'),
  crashEdit: $('crashEdit'),
  flash: $('flash'),
};

/* Renderer / scene / atmosphere */

const renderer = new THREE.WebGLRenderer({
  canvas: ui.canvas,
  antialias: true,
  powerPreference: 'high-performance',
});
renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
renderer.setSize(window.innerWidth, window.innerHeight);
renderer.outputColorSpace = THREE.SRGBColorSpace;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.08;
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;

const scene = new THREE.Scene();
scene.fog = new THREE.Fog(0xb8d3e1, 4300, 17500);

const camera = new THREE.PerspectiveCamera(62, window.innerWidth / window.innerHeight, 0.5, 28000);
camera.position.set(0, 750, 180);

const sunDirection = new THREE.Vector3(0.46, 0.43, -0.77).normalize();

const skyMaterial = new THREE.ShaderMaterial({
  side: THREE.BackSide,
  depthWrite: false,
  uniforms: {
    topColor: { value: new THREE.Color(0x3579b3) },
    horizonColor: { value: new THREE.Color(0xc3dce8) },
    sunColor: { value: new THREE.Color(0xfff0c8) },
    sunDirection: { value: sunDirection },
  },
  vertexShader: `
    varying vec3 vWorldPosition;
    void main() {
      vec4 worldPosition = modelMatrix * vec4(position, 1.0);
      vWorldPosition = worldPosition.xyz;
      gl_Position = projectionMatrix * viewMatrix * worldPosition;
    }
  `,
  fragmentShader: `
    uniform vec3 topColor;
    uniform vec3 horizonColor;
    uniform vec3 sunColor;
    uniform vec3 sunDirection;
    varying vec3 vWorldPosition;
    void main() {
      vec3 dir = normalize(vWorldPosition);
      float height = clamp(dir.y, -0.2, 1.0);
      float blend = pow(max(height, 0.0), 0.62);
      vec3 col = mix(horizonColor, topColor, blend);
      float sunDot = max(dot(dir, sunDirection), 0.0);
      col += sunColor * (pow(sunDot, 820.0) * 3.0 + pow(sunDot, 16.0) * 0.13);
      col = mix(col, vec3(0.56, 0.68, 0.75), smoothstep(0.0, -0.18, height) * 0.56);
      gl_FragColor = vec4(col, 1.0);
      #include <tonemapping_fragment>
      #include <colorspace_fragment>
    }
  `,
});
const sky = new THREE.Mesh(new THREE.SphereGeometry(20000, 32, 20), skyMaterial);
sky.frustumCulled = false;
scene.add(sky);

const hemi = new THREE.HemisphereLight(0xc3e5ff, 0x53603f, 0.92);
scene.add(hemi);

const sunLight = new THREE.DirectionalLight(0xfff0d2, 2.45);
sunLight.position.copy(sunDirection).multiplyScalar(7000);
sunLight.castShadow = true;
sunLight.shadow.mapSize.set(2048, 2048);
sunLight.shadow.camera.left = -4200;
sunLight.shadow.camera.right = 4200;
sunLight.shadow.camera.top = 4200;
sunLight.shadow.camera.bottom = -4200;
sunLight.shadow.camera.near = 1000;
sunLight.shadow.camera.far = 16000;
sunLight.shadow.bias = -0.00025;
sunLight.shadow.normalBias = 3;
scene.add(sunLight);
scene.add(sunLight.target);

const fillLight = new THREE.DirectionalLight(0x92c4e6, 0.38);
fillLight.position.set(-3000, 2200, 3500);
scene.add(fillLight);

/* Ocean */

function makeWaterTexture() {
  const c = document.createElement('canvas');
  c.width = 512;
  c.height = 512;
  const ctx = c.getContext('2d');
  const g = ctx.createLinearGradient(0, 0, 512, 512);
  g.addColorStop(0, '#174f61');
  g.addColorStop(0.5, '#1b5c70');
  g.addColorStop(1, '#123f51');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, 512, 512);

  let seed = 9;
  const rand = () => {
    seed = (seed * 1664525 + 1013904223) % 4294967296;
    return seed / 4294967296;
  };

  for (let i = 0; i < 240; i++) {
    const x = rand() * 512;
    const y = rand() * 512;
    const len = 6 + rand() * 34;
    ctx.strokeStyle = `rgba(180, 228, 235, ${0.025 + rand() * 0.07})`;
    ctx.lineWidth = 0.5 + rand() * 1.4;
    ctx.beginPath();
    ctx.moveTo(x, y);
    ctx.quadraticCurveTo(x + len * 0.5, y - 1.5, x + len, y);
    ctx.stroke();
  }

  const tex = new THREE.CanvasTexture(c);
  tex.wrapS = THREE.RepeatWrapping;
  tex.wrapT = THREE.RepeatWrapping;
  tex.repeat.set(90, 90);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.anisotropy = Math.min(8, renderer.capabilities.getMaxAnisotropy());
  return tex;
}

const waterTexture = makeWaterTexture();
const ocean = new THREE.Mesh(
  new THREE.PlaneGeometry(60000, 60000),
  new THREE.MeshStandardMaterial({ map: waterTexture, color: 0xc3e5e9, roughness: 0.34, metalness: 0.18 })
);
ocean.rotation.x = -Math.PI / 2;
ocean.position.y = SEA_LEVEL;
ocean.receiveShadow = true;
scene.add(ocean);

/* Clouds */

function makeCloudTexture() {
  const c = document.createElement('canvas');
  c.width = 256;
  c.height = 128;
  const ctx = c.getContext('2d');
  let seed = 31;
  const rand = () => {
    seed = (seed * 1664525 + 1013904223) % 4294967296;
    return seed / 4294967296;
  };
  for (let i = 0; i < 24; i++) {
    const x = 36 + rand() * 184;
    const y = 52 + rand() * 42;
    const r = 18 + rand() * 34;
    const grad = ctx.createRadialGradient(x, y, 0, x, y, r);
    grad.addColorStop(0, 'rgba(255,255,255,0.32)');
    grad.addColorStop(0.55, 'rgba(248,252,255,0.16)');
    grad.addColorStop(1, 'rgba(245,250,255,0)');
    ctx.fillStyle = grad;
    ctx.beginPath();
    ctx.arc(x, y, r, 0, Math.PI * 2);
    ctx.fill();
  }
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

const cloudTexture = makeCloudTexture();
const cloudGroup = new THREE.Group();
scene.add(cloudGroup);

let cloudSeed = 47;
const cloudRand = () => {
  cloudSeed = (cloudSeed * 1664525 + 1013904223) % 4294967296;
  return cloudSeed / 4294967296;
};

for (let i = 0; i < 46; i++) {
  const material = new THREE.SpriteMaterial({
    map: cloudTexture,
    color: 0xffffff,
    transparent: true,
    opacity: 0.26 + cloudRand() * 0.3,
    depthWrite: false,
    fog: true,
  });
  const sprite = new THREE.Sprite(material);
  const angle = cloudRand() * Math.PI * 2;
  const radius = 1600 + cloudRand() * 8600;
  const size = 700 + cloudRand() * 1700;
  sprite.position.set(Math.cos(angle) * radius, 520 + cloudRand() * 1450, Math.sin(angle) * radius);
  sprite.scale.set(size * 1.75, size * 0.66, 1);
  cloudGroup.add(sprite);
}

/* —— 环境：时间 / 季节 / 天气 ——
   env 是单一数据源（SSOT），所有场景视觉统一由 applyEnvironment 应用，
   避免多个入口各自改灯光/雾/天空导致状态不一致。 */

const env = {
  time: 12,        // 0–24 时
  season: 1,       // 0 春 · 1 夏 · 2 秋 · 3 冬
  weather: 0,      // 0 晴 · 1 多云 · 2 阴 · 3 雨 · 4 雪 · 5 雾
};

const SEASON_NAMES = ['春', '夏', '秋', '冬'];
const WEATHER_NAMES = ['晴', '多云', '阴', '雨', '雪', '雾'];

const WEATHER_PRESETS = [
  { skyTop: 0x3a7cb8, skyHorizon: 0xcfe2ee, sun: 0xfff0d2, sunMul: 1.0, hemiSky: 0xc3e5ff, hemiGround: 0x53603f, hemiMul: 1.0, fog: 0xb8d3e1, fogNear: 4300, fogFar: 17500, cloud: 1.0, cloudColor: 0xffffff, exposure: 1.08, rain: false, snow: false },
  { skyTop: 0x6f8aa3, skyHorizon: 0xb9c8d4, sun: 0xfff0d2, sunMul: 0.62, hemiSky: 0xcdd9e4, hemiGround: 0x5a5f4e, hemiMul: 1.05, fog: 0xa9bcc8, fogNear: 3600, fogFar: 15000, cloud: 1.4, cloudColor: 0xe8eef2, exposure: 1.0, rain: false, snow: false },
  { skyTop: 0x5d6770, skyHorizon: 0x9aa4ac, sun: 0xcdd6dd, sunMul: 0.28, hemiSky: 0xb9c2ca, hemiGround: 0x55534a, hemiMul: 1.15, fog: 0x97a1aa, fogNear: 2800, fogFar: 12000, cloud: 1.55, cloudColor: 0xc6ccd1, exposure: 0.96, rain: false, snow: false },
  { skyTop: 0x3c4650, skyHorizon: 0x6b7782, sun: 0x9fb0bd, sunMul: 0.2, hemiSky: 0x94a3b0, hemiGround: 0x3f4338, hemiMul: 1.1, fog: 0x6e7c88, fogNear: 1400, fogFar: 7200, cloud: 1.6, cloudColor: 0x8d96a0, exposure: 0.9, rain: true, snow: false },
  { skyTop: 0x8a97a3, skyHorizon: 0xc4cdd4, sun: 0xe6edf2, sunMul: 0.4, hemiSky: 0xd6dde3, hemiGround: 0x9aa0a6, hemiMul: 1.1, fog: 0xbcc4cb, fogNear: 1800, fogFar: 9000, cloud: 1.5, cloudColor: 0xeef2f5, exposure: 1.0, rain: false, snow: true },
  { skyTop: 0x9aa3ab, skyHorizon: 0xcfd5da, sun: 0xdde3e8, sunMul: 0.45, hemiSky: 0xc6ccd2, hemiGround: 0x7c8086, hemiMul: 1.05, fog: 0xb8c0c6, fogNear: 350, fogFar: 2600, cloud: 0.9, cloudColor: 0xffffff, exposure: 1.0, rain: false, snow: false },
];

const SUN_BASE_INTENSITY = 2.45;
const HEMI_BASE_INTENSITY = 0.92;
const FILL_BASE_INTENSITY = 0.38;
let lastSeason = env.season;

/* 由小时计算太阳方向：06:00 东升、12:00 南中天、18:00 西落，夜间位于地平线下 */
function sunDirFromTime(hour) {
  const t = (hour - 6) / 12;
  const az = t * Math.PI;
  const y = Math.sin(t * Math.PI);
  const horiz = Math.sqrt(Math.max(0, 1 - y * y));
  return new THREE.Vector3(-horiz * Math.cos(az), y, horiz * Math.sin(az)).normalize();
}

function formatTimeLabel(hour) {
  const h = Math.floor(hour) % 24;
  const m = Math.round((hour - Math.floor(hour)) * 60);
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
}

/* 夜空星点（跟随相机） */
const stars = (() => {
  const COUNT = 1400;
  const positions = new Float32Array(COUNT * 3);
  for (let i = 0; i < COUNT; i++) {
    const theta = Math.random() * Math.PI * 2;
    const phi = Math.acos(Math.random()); // 上半球
    const r = 18800;
    positions[i * 3] = r * Math.sin(phi) * Math.cos(theta);
    positions[i * 3 + 1] = r * Math.cos(phi) + 300;
    positions[i * 3 + 2] = r * Math.sin(phi) * Math.sin(theta);
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  const mat = new THREE.PointsMaterial({ color: 0xffffff, size: 42, sizeAttenuation: true, transparent: true, opacity: 0, depthWrite: false, fog: false });
  const pts = new THREE.Points(geo, mat);
  pts.frustumCulled = false;
  scene.add(pts);
  return pts;
})();

/* 记录每朵云的基础不透明度，便于按天气/时间缩放 */
cloudGroup.children.forEach((s) => { s.material.userData.baseOpacity = s.material.opacity; });

/* 天气粒子贴图 */
function makeParticleTexture(kind) {
  const c = document.createElement('canvas');
  c.width = 64; c.height = 64;
  const ctx = c.getContext('2d');
  if (kind === 'rain') {
    const g = ctx.createLinearGradient(32, 6, 32, 58);
    g.addColorStop(0, 'rgba(255,255,255,0)');
    g.addColorStop(0.5, 'rgba(225,240,255,0.85)');
    g.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = g;
    ctx.fillRect(29, 4, 6, 56);
  } else {
    const g = ctx.createRadialGradient(32, 32, 0, 32, 32, 22);
    g.addColorStop(0, 'rgba(255,255,255,0.95)');
    g.addColorStop(0.5, 'rgba(245,250,255,0.5)');
    g.addColorStop(1, 'rgba(245,250,255,0)');
    ctx.fillStyle = g;
    ctx.beginPath(); ctx.arc(32, 32, 22, 0, Math.PI * 2); ctx.fill();
  }
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

const WEATHER_COUNT = 900;
const WEATHER_BOX = { w: 1300, h: 950, d: 1300 };

function makeWeatherParticles(kind) {
  const isRain = kind === 'rain';
  const positions = new Float32Array(WEATHER_COUNT * 3);
  const velocities = new Float32Array(WEATHER_COUNT * 3);
  for (let i = 0; i < WEATHER_COUNT; i++) {
    positions[i * 3] = (Math.random() - 0.5) * WEATHER_BOX.w;
    positions[i * 3 + 1] = Math.random() * WEATHER_BOX.h;
    positions[i * 3 + 2] = (Math.random() - 0.5) * WEATHER_BOX.d;
    if (isRain) {
      velocities[i * 3] = (Math.random() - 0.5) * 30;
      velocities[i * 3 + 1] = -(1500 + Math.random() * 600);
      velocities[i * 3 + 2] = (Math.random() - 0.5) * 30;
    } else {
      velocities[i * 3] = (Math.random() - 0.5) * 26;
      velocities[i * 3 + 1] = -(40 + Math.random() * 60);
      velocities[i * 3 + 2] = (Math.random() - 0.5) * 26;
    }
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  const mat = new THREE.PointsMaterial({
    map: makeParticleTexture(kind),
    size: isRain ? 110 : 52,
    sizeAttenuation: true,
    transparent: true,
    opacity: 0.85,
    depthWrite: false,
    fog: true,
    color: 0xffffff,
  });
  const pts = new THREE.Points(geo, mat);
  pts.frustumCulled = false;
  pts.visible = false;
  pts.userData.velocities = velocities;
  scene.add(pts);
  return pts;
}
const rainPoints = makeWeatherParticles('rain');
const snowPoints = makeWeatherParticles('snow');

/* 单一权威应用函数：把 env 整体写入场景 */
const _envCol = new THREE.Color();
function applyEnvironment() {
  const w = WEATHER_PRESETS[env.weather];
  const dir = sunDirFromTime(env.time);
  const daylight = clamp(dir.y * 1.4 + 0.15, 0, 1); // 正午→1，深夜→0

  sunDirection.copy(dir);
  sunLight.position.copy(dir).multiplyScalar(7000);
  skyMaterial.uniforms.sunDirection.value.copy(dir);

  skyMaterial.uniforms.topColor.value.setHex(0x050912).lerp(_envCol.setHex(w.skyTop), daylight);
  skyMaterial.uniforms.horizonColor.value.setHex(0x1a2433).lerp(_envCol.setHex(w.skyHorizon), daylight);
  skyMaterial.uniforms.sunColor.value.setHex(0x2a3a55).lerp(_envCol.setHex(w.sun), daylight);

  sunLight.color.copy(skyMaterial.uniforms.sunColor.value);
  sunLight.intensity = SUN_BASE_INTENSITY * w.sunMul * daylight;
  hemi.color.setHex(0x16233a).lerp(_envCol.setHex(w.hemiSky), daylight);
  hemi.groundColor.setHex(w.hemiGround);
  hemi.intensity = HEMI_BASE_INTENSITY * w.hemiMul * (0.35 + 0.65 * daylight);
  fillLight.intensity = FILL_BASE_INTENSITY * daylight;

  scene.fog.color.setHex(0x0a1220).lerp(_envCol.setHex(w.fog), daylight);
  scene.fog.near = w.fogNear;
  scene.fog.far = w.fogFar;

  renderer.toneMappingExposure = w.exposure * (0.55 + 0.45 * daylight);

  const cloudVis = 0.35 + 0.65 * daylight;
  cloudGroup.children.forEach((s) => {
    const base = s.material.userData.baseOpacity ?? 0.3;
    s.material.opacity = base * w.cloud * cloudVis;
    s.material.color.setHex(w.cloudColor).lerp(_envCol.setHex(0x1a2230), 1 - daylight);
  });

  stars.material.opacity = clamp(1 - daylight * 1.7, 0, 0.92);

  rainPoints.visible = w.rain;
  snowPoints.visible = w.snow;
  rainPoints.material.opacity = 0.85 * (0.55 + 0.45 * daylight);
  snowPoints.material.opacity = 0.92 * (0.6 + 0.4 * daylight);

  // 季节变化需重算地形顶点色与树木（仅在切换时重建）
  if (heights.length && env.season !== lastSeason) {
    lastSeason = env.season;
    rebuildTerrain(heights, runway, water);
  }
}

/* 每帧更新：雨雪粒子跟随相机下落 */
function updateWeather(dt) {
  const cp = camera.position;
  rainPoints.position.copy(cp);
  snowPoints.position.copy(cp);
  stars.position.copy(cp);

  const step = (pts) => {
    if (!pts.visible) return;
    const pos = pts.geometry.attributes.position.array;
    const vel = pts.userData.velocities;
    const hw = WEATHER_BOX.w / 2, hd = WEATHER_BOX.d / 2;
    for (let i = 0; i < WEATHER_COUNT; i++) {
      const ix = i * 3;
      pos[ix] += vel[ix] * dt;
      pos[ix + 1] += vel[ix + 1] * dt;
      pos[ix + 2] += vel[ix + 2] * dt;
      if (pos[ix] > hw) pos[ix] -= WEATHER_BOX.w; else if (pos[ix] < -hw) pos[ix] += WEATHER_BOX.w;
      if (pos[ix + 2] > hd) pos[ix + 2] -= WEATHER_BOX.d; else if (pos[ix + 2] < -hd) pos[ix + 2] += WEATHER_BOX.d;
      if (pos[ix + 1] < 0) pos[ix + 1] += WEATHER_BOX.h;
    }
    pts.geometry.attributes.position.needsUpdate = true;
  };
  step(rainPoints);
  step(snowPoints);
}

/* Terrain */

const terrainGroup = new THREE.Group();
scene.add(terrainGroup);

const terrainMaterial = new THREE.MeshStandardMaterial({
  vertexColors: true,
  roughness: 0.94,
  metalness: 0,
  flatShading: true,
});

const gridMaterial = new THREE.LineBasicMaterial({
  color: 0xd8f5ff,
  transparent: true,
  opacity: 0.09,
  depthWrite: false,
});

const runwayMarksMaterial = new THREE.LineBasicMaterial({
  color: 0xf4f8fa,
  transparent: true,
  opacity: 0.92,
  depthWrite: false,
});

const treeTrunkGeometry = new THREE.CylinderGeometry(0.65, 0.95, 6, 5);
treeTrunkGeometry.translate(0, 3, 0);
const treeConeGeometry = new THREE.ConeGeometry(5, 15, 6);
treeConeGeometry.translate(0, 12.5, 0);
const treeTopGeometry = new THREE.ConeGeometry(3.4, 11, 6);
treeTopGeometry.translate(0, 20, 0);

const treeTrunkMaterial = new THREE.MeshStandardMaterial({ color: 0x5b4531, roughness: 1 });
const treeFoliageMaterial = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 0.95, flatShading: true });
const treeTopMaterial = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 0.95, flatShading: true });

let heights = [];
let runway = [];
let water = [];
let cols = 0;
let rows = 0;
let originX = 0;
let originZ = 0;
let maxTerrainHeight = 0;
let terrainMesh = null;
let gridMesh = null;
let runwayMarks = null;
let treeMeshes = [];

function hash2(r, c) {
  const x = Math.sin(r * 127.1 + c * 311.7) * 43758.5453123;
  return x - Math.floor(x);
}

function mulberry32(seed) {
  return function () {
    seed |= 0;
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function generateIsland(n = 18) {
  const data = [];
  const mid = (n - 1) / 2;
  for (let r = 0; r < n; r++) {
    const row = [];
    for (let c = 0; c < n; c++) {
      const dx = (c - mid) / (mid + 0.6);
      const dz = (r - mid) / (mid + 0.6);
      const d = Math.sqrt(dx * dx + dz * dz);
      let h = (1 - Math.pow(clamp(d, 0, 1.2), 1.18)) * 10.5;
      h += Math.sin(c * 0.8 + 0.4) * 1.7;
      h += Math.cos(r * 0.64 - 0.3) * 1.5;
      h += Math.sin((r + c) * 0.34) * 1.1;
      h = Math.round(h * 0.86);
      row.push(clamp(h, 0, 10));
    }
    data.push(row);
  }
  return data;
}

function topColorFor(h, r, c, isRunway, isWater) {
  if (isRunway) return new THREE.Color(0x23262b);
  const n = hash2(r, c);
  const color = new THREE.Color();
  if (isWater) color.setHSL(0.545 + n * 0.02, 0.62, 0.28 + n * 0.045);
  else if (h <= 1) color.setHSL(0.26 + n * 0.018, 0.34, 0.35 + n * 0.03);
  else if (h <= 4) color.setHSL(0.235 + n * 0.02, 0.33, 0.39 + n * 0.035);
  else if (h <= 7) color.setHSL(0.18 + n * 0.018, 0.26, 0.42 + n * 0.03);
  else if (h <= 10) color.setHSL(0.105, 0.14, 0.45 + n * 0.03);
  else color.setHSL(0.55, 0.055, 0.72 + n * 0.04);

  // 季节偏移（env.season：0 春 1 夏 2 秋 3 冬）
  const S = (typeof env !== 'undefined') ? env.season : 1;
  if (!isWater) {
    if (S === 3) {
      // 冬：雪线降至 5 格，整体偏冷、降低饱和
      if (h >= 5) color.setHSL(0.58, 0.06, 0.78 + n * 0.05);
      else color.offsetHSL(0.02, -0.2, -0.02);
    } else if (S === 2) {
      color.offsetHSL(-0.05, 0.03, -0.05);          // 秋：偏橙棕、略暗
    } else if (S === 0) {
      color.offsetHSL(0.01, 0.07, 0.04);            // 春：偏亮绿
    }
    // 夏：保持原色
  }

  color.multiplyScalar((r + c) % 2 === 0 ? 1.015 : 0.975);
  return color;
}

function buildTerrainGeometry(data, rw, ww) {
  const positions = [];
  const colors = [];
  const indices = [];
  const baseY = -48;

  const pushQuad = (a, b, c, d, color) => {
    const base = positions.length / 3;
    positions.push(a[0], a[1], a[2], b[0], b[1], b[2], c[0], c[1], c[2], d[0], d[1], d[2]);
    for (let i = 0; i < 4; i++) colors.push(color.r, color.g, color.b);
    indices.push(base, base + 1, base + 2, base, base + 2, base + 3);
  };

  const topColors = [];
  for (let r = 0; r < rows; r++) {
    topColors[r] = [];
    for (let c = 0; c < cols; c++) topColors[r][c] = topColorFor(data[r][c], r, c, rw[r][c], ww[r][c]);
  }

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const h = data[r][c];
      const top = h * HEIGHT_UNIT;
      const x0 = originX + c * CELL;
      const x1 = x0 + CELL;
      const z0 = originZ + r * CELL;
      const z1 = z0 + CELL;
      const topColor = topColors[r][c];
      const lipHeight = Math.min(2.8, top - baseY);
      const lipY = top - lipHeight;
      const dirtColor = new THREE.Color(0x65523c).lerp(topColor, 0.09).multiplyScalar(0.68 + hash2(r, c) * 0.1);
      const lipColor = topColor.clone().multiplyScalar(0.76);

      pushQuad([x0, top, z0], [x0, top, z1], [x1, top, z1], [x1, top, z0], topColor);

      const northH = r === 0 ? -1 : data[r - 1][c];
      const southH = r === rows - 1 ? -1 : data[r + 1][c];
      const westH = c === 0 ? -1 : data[r][c - 1];
      const eastH = c === cols - 1 ? -1 : data[r][c + 1];

      if (northH < h) {
        pushQuad([x0, baseY, z0], [x0, lipY, z0], [x1, lipY, z0], [x1, baseY, z0], dirtColor);
        pushQuad([x0, lipY, z0], [x0, top, z0], [x1, top, z0], [x1, lipY, z0], lipColor);
      }
      if (southH < h) {
        pushQuad([x1, baseY, z1], [x1, lipY, z1], [x0, lipY, z1], [x0, baseY, z1], dirtColor);
        pushQuad([x1, lipY, z1], [x1, top, z1], [x0, top, z1], [x0, lipY, z1], lipColor);
      }
      if (westH < h) {
        pushQuad([x0, baseY, z1], [x0, lipY, z1], [x0, lipY, z0], [x0, baseY, z0], dirtColor);
        pushQuad([x0, lipY, z1], [x0, top, z1], [x0, top, z0], [x0, lipY, z0], lipColor);
      }
      if (eastH < h) {
        pushQuad([x1, baseY, z0], [x1, lipY, z0], [x1, lipY, z1], [x1, baseY, z1], dirtColor);
        pushQuad([x1, lipY, z0], [x1, top, z0], [x1, top, z1], [x1, lipY, z1], lipColor);
      }
    }
  }

  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geometry.setAttribute('color', new THREE.Float32BufferAttribute(colors, 3));
  geometry.setIndex(indices);
  geometry.computeVertexNormals();
  geometry.computeBoundingSphere();
  return geometry;
}

function buildTerrainGrid(data, rw, ww) {
  const positions = [];
  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      if (rw[r][c] || ww[r][c]) continue; // 跑道与水面不画地形网格线
      const x0 = originX + c * CELL;
      const x1 = x0 + CELL;
      const z0 = originZ + r * CELL;
      const z1 = z0 + CELL;
      const y = data[r][c] * HEIGHT_UNIT + 0.14;
      positions.push(x0, y, z0, x1, y, z0, x1, y, z0, x1, y, z1);
      positions.push(x1, y, z1, x0, y, z1, x0, y, z1, x0, y, z0);
    }
  }
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  return new THREE.LineSegments(geometry, gridMaterial);
}

function buildRunwayMarks(data, rw) {
  const positions = [];
  const add = (x1, z1, x2, z2, y) => positions.push(x1, y, z1, x2, y, z2);

  // 横向跑道
  for (let r = 0; r < rows; r++) {
    let c = 0;
    while (c < cols) {
      if (!rw[r][c]) { c++; continue; }
      let c1 = c;
      while (c1 < cols && rw[r][c1]) c1++;
      const y = data[r][c] * HEIGHT_UNIT + 0.42;
      const z = originZ + (r + 0.5) * CELL;
      const xStart = originX + c * CELL + CELL * 0.5;
      const xEnd = originX + (c1 - 1) * CELL + CELL * 0.5;
      const dash = 10, gap = 8;
      for (let x = xStart + 5; x < xEnd - 5; x += dash + gap) add(x, z, Math.min(x + dash, xEnd - 5), z, y);
      for (const end of [xStart + 8, xEnd - 8]) {
        for (let i = -3; i <= 3; i++) add(end - 7, z + i * 5.5, end + 7, z + i * 5.5, y + 0.02);
      }
      c = c1;
    }
  }
  // 纵向跑道
  for (let c = 0; c < cols; c++) {
    let r = 0;
    while (r < rows) {
      if (!rw[r][c]) { r++; continue; }
      let r1 = r;
      while (r1 < rows && rw[r1][c]) r1++;
      const y = data[r][c] * HEIGHT_UNIT + 0.42;
      const x = originX + (c + 0.5) * CELL;
      const zStart = originZ + r * CELL + CELL * 0.5;
      const zEnd = originZ + (r1 - 1) * CELL + CELL * 0.5;
      const dash = 10, gap = 8;
      for (let z = zStart + 5; z < zEnd - 5; z += dash + gap) add(x, z, x, Math.min(z + dash, zEnd - 5), y);
      for (const end of [zStart + 8, zEnd - 8]) {
        for (let i = -3; i <= 3; i++) add(x + i * 5.5, end - 7, x + i * 5.5, end + 7, y + 0.02);
      }
      r = r1;
    }
  }

  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  const lines = new THREE.LineSegments(geometry, runwayMarksMaterial);
  lines.renderOrder = 3;
  return lines;
}

function buildTrees(data, rw, ww) {
  const rand = mulberry32(8123 + rows * 97 + cols * 31);
  const points = [];

  // 季节配色（env.season：0 春 1 夏 2 秋 3 冬）
  const S = (typeof env !== 'undefined') ? env.season : 1;
  let hueBase = 0.26, satF = 0.33, satT = 0.3, lightF = 0.24, lightT = 0.28;
  if (S === 0) { hueBase = 0.28; satF = 0.4; satT = 0.36; lightF = 0.27; lightT = 0.31; }       // 春：嫩绿
  else if (S === 2) { hueBase = 0.075; satF = 0.5; satT = 0.46; lightF = 0.27; lightT = 0.3; }   // 秋：橙黄
  else if (S === 3) { hueBase = 0.55; satF = 0.08; satT = 0.06; lightF = 0.66; lightT = 0.72; } // 冬：积雪

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const h = data[r][c];
      if (rw[r][c] || ww[r][c]) continue;
      if (h < 1 || h > 6) continue;
      const nh = [
        r > 0 ? data[r - 1][c] : h,
        r < rows - 1 ? data[r + 1][c] : h,
        c > 0 ? data[r][c - 1] : h,
        c < cols - 1 ? data[r][c + 1] : h,
      ];
      const slope = Math.max(...nh.map((n) => Math.abs(n - h)));
      if (slope > 1) continue;
      const count = rand() < 0.58 ? (rand() < 0.22 ? 2 : 1) : 0;
      for (let i = 0; i < count; i++) {
        points.push({
          x: originX + c * CELL + CELL * (0.18 + rand() * 0.64),
          y: h * HEIGHT_UNIT,
          z: originZ + r * CELL + CELL * (0.18 + rand() * 0.64),
          scale: 0.62 + rand() * 0.78,
          rotation: rand() * Math.PI * 2,
          shade: 0.84 + rand() * 0.3,
          hue: hueBase + rand() * 0.035,
        });
      }
    }
  }

  treeMeshes = [];
  if (!points.length) return;

  const trunkMesh = new THREE.InstancedMesh(treeTrunkGeometry, treeTrunkMaterial, points.length);
  const foliageMesh = new THREE.InstancedMesh(treeConeGeometry, treeFoliageMaterial, points.length);
  const topMesh = new THREE.InstancedMesh(treeTopGeometry, treeTopMaterial, points.length);
  const dummy = new THREE.Object3D();
  const color = new THREE.Color();

  points.forEach((p, i) => {
    dummy.position.set(p.x, p.y, p.z);
    dummy.rotation.set(0, p.rotation, 0);
    dummy.scale.setScalar(p.scale);
    dummy.updateMatrix();
    trunkMesh.setMatrixAt(i, dummy.matrix);
    foliageMesh.setMatrixAt(i, dummy.matrix);
    topMesh.setMatrixAt(i, dummy.matrix);
    color.setHSL(p.hue, satF, lightF * p.shade);
    foliageMesh.setColorAt(i, color);
    color.setHSL(p.hue + 0.01, satT, lightT * p.shade);
    topMesh.setColorAt(i, color);
  });

  trunkMesh.instanceMatrix.needsUpdate = true;
  foliageMesh.instanceMatrix.needsUpdate = true;
  topMesh.instanceMatrix.needsUpdate = true;
  if (foliageMesh.instanceColor) foliageMesh.instanceColor.needsUpdate = true;
  if (topMesh.instanceColor) topMesh.instanceColor.needsUpdate = true;
  for (const mesh of [trunkMesh, foliageMesh, topMesh]) {
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    terrainGroup.add(mesh);
  }
  treeMeshes = [trunkMesh, foliageMesh, topMesh];
}

function rebuildTerrain(data, runwayGrid, waterGrid) {
  if (!data || !data.length || !data[0] || !data[0].length) return;

  heights = data.map((row) => row.slice());
  rows = heights.length;
  cols = heights[0].length;
  runway = runwayGrid && runwayGrid.length === rows
    ? runwayGrid.map((row) => row.slice())
    : Array.from({ length: rows }, () => Array(cols).fill(false));
  water = waterGrid && waterGrid.length === rows
    ? waterGrid.map((row) => row.slice())
    : Array.from({ length: rows }, () => Array(cols).fill(false));
  originX = -(cols * CELL) / 2;
  originZ = -(rows * CELL) / 2;
  maxTerrainHeight = 0;
  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) maxTerrainHeight = Math.max(maxTerrainHeight, heights[r][c]);
  }

  for (const child of [...terrainGroup.children]) {
    terrainGroup.remove(child);
    if (child === terrainMesh && child.geometry) child.geometry.dispose();
    if (child === gridMesh && child.geometry) child.geometry.dispose();
    if (child === runwayMarks && child.geometry) child.geometry.dispose();
    if (child.isInstancedMesh) child.dispose();
  }

  terrainMesh = new THREE.Mesh(buildTerrainGeometry(heights, runway, water), terrainMaterial);
  terrainMesh.castShadow = true;
  terrainMesh.receiveShadow = true;
  terrainGroup.add(terrainMesh);

  gridMesh = buildTerrainGrid(heights, runway, water);
  gridMesh.renderOrder = 2;
  terrainGroup.add(gridMesh);

  runwayMarks = buildRunwayMarks(heights, runway);
  terrainGroup.add(runwayMarks);

  buildTrees(heights, runway, water);

  ui.fieldMeta.textContent = `${cols} × ${rows} 格`;
  ui.miniDims.textContent = `${cols} × ${rows}`;
  ui.maxHeightMeta.textContent = `最高 ${maxTerrainHeight} 格 · ${maxTerrainHeight * HEIGHT_UNIT} m`;
}

function cellAt(x, z) {
  if (!rows || !cols) return null;
  const c = Math.floor((x - originX) / CELL);
  const r = Math.floor((z - originZ) / CELL);
  if (r < 0 || r >= rows || c < 0 || c >= cols) return null;
  return { r, c };
}

function isRunwayAt(x, z) {
  const cell = cellAt(x, z);
  return !!cell && !!runway[cell.r][cell.c];
}

function isWaterAt(x, z) {
  const cell = cellAt(x, z);
  return !!cell && !!water[cell.r][cell.c];
}

function getGroundHeight(x, z) {
  const cell = cellAt(x, z);
  if (!cell) return SEA_LEVEL;
  return heights[cell.r][cell.c] * HEIGHT_UNIT;
}

/* Terrain input parsing & presets */

function heightsToText(data, rw, ww) {
  return data
    .map((row, r) => `(${row.map((v, c) => (rw && rw[r] && rw[r][c] ? 'R' : ww && ww[r] && ww[r][c] ? 'W' : v)).join(',')})`)
    .join('\n');
}

function parseTerrainText(text) {
  const lines = text.split(/\r?\n/).map((line) => line.trim()).filter(Boolean);
  if (!lines.length) throw new Error('请输入至少一行高度数据。');
  if (lines.length > MAX_ROWS) throw new Error(`最多支持 ${MAX_ROWS} 行地形。`);

  let clamped = 0;
  let ragged = false;

  const rawRows = lines.map((line, index) => {
    const cleaned = line.replace(/[()[\]{}]/g, ' ');
    const tokens = cleaned.split(/[,，;；\s]+/).filter(Boolean);
    if (!tokens.length) throw new Error(`第 ${index + 1} 行没有有效数据。`);
    if (tokens.length > MAX_COLS) throw new Error(`第 ${index + 1} 行超过 ${MAX_COLS} 格。`);
    return tokens.map((token) => {
      const up = token.toUpperCase();
      if (up === 'R' || up === 'RWY' || up === '跑道') return { type: 'r' };
      if (up === 'W' || up === 'WATER' || up === 'RIVER' || up === '水' || up === '河' || up === '江') return { type: 'w' };
      const value = Number(token);
      if (!Number.isFinite(value)) throw new Error(`第 ${index + 1} 行无法识别“${token}”。`);
      return { type: 'num', value };
    });
  });

  const width = Math.max(...rawRows.map((row) => row.length));
  rawRows.forEach((row) => {
    if (row.length !== width) ragged = true;
    while (row.length < width) row.push({ type: 'num', value: 0 });
  });

  const rowCount = rawRows.length;
  const numData = Array.from({ length: rowCount }, () => Array(width).fill(0));
  const runwayGrid = Array.from({ length: rowCount }, () => Array(width).fill(false));
  const waterGrid = Array.from({ length: rowCount }, () => Array(width).fill(false));

  rawRows.forEach((row, r) => row.forEach((tok, c) => {
    if (tok.type === 'num') {
      const rounded = Math.round(tok.value);
      if (rounded !== tok.value || rounded < 0 || rounded > MAX_HEIGHT) clamped++;
      numData[r][c] = clamp(rounded, 0, MAX_HEIGHT);
    }
  }));

  const resolveRunwayHeight = (r, c) => {
    let best = Infinity;
    for (let i = c - 1; i >= 0; i--) if (rawRows[r][i].type === 'num') { best = Math.min(best, numData[r][i]); break; }
    for (let i = c + 1; i < width; i++) if (rawRows[r][i].type === 'num') { best = Math.min(best, numData[r][i]); break; }
    for (let i = r - 1; i >= 0; i--) if (rawRows[i][c].type === 'num') { best = Math.min(best, numData[i][c]); break; }
    for (let i = r + 1; i < rowCount; i++) if (rawRows[i][c].type === 'num') { best = Math.min(best, numData[i][c]); break; }
    return Number.isFinite(best) ? best : 0;
  };

  // 水域：水面比最近邻陆地低 1 格，形成河床/湖面
  const resolveWaterHeight = (r, c) => {
    const bank = resolveRunwayHeight(r, c);
    return Math.max(0, bank - 1);
  };

  rawRows.forEach((row, r) => row.forEach((tok, c) => {
    if (tok.type === 'r') {
      runwayGrid[r][c] = true;
      numData[r][c] = resolveRunwayHeight(r, c);
    } else if (tok.type === 'w') {
      waterGrid[r][c] = true;
      numData[r][c] = resolveWaterHeight(r, c);
    }
  }));

  return { data: numData, runway: runwayGrid, water: waterGrid, clamped, ragged };
}

function presetHills() {
  const n = 16;
  const data = [];
  for (let r = 0; r < n; r++) {
    const row = [];
    for (let c = 0; c < n; c++) {
      let h = 3.2 + Math.sin(c * 0.62) * 2.4 + Math.cos(r * 0.48) * 2 + Math.sin((r + c) * 0.36) * 1.4;
      h += Math.cos((c - r) * 0.5) * 0.8;
      row.push(clamp(Math.round(h), 0, 9));
    }
    data.push(row);
  }
  return data;
}

function presetCanyon() {
  const n = 18;
  const data = [];
  for (let r = 0; r < n; r++) {
    const row = [];
    const center = 8.5 + Math.sin(r * 0.52) * 2.6;
    for (let c = 0; c < n; c++) {
      const valley = Math.abs(c - center);
      let h = 9.5 - Math.max(0, 3.1 - valley) * 3.1;
      h += Math.sin(r * 0.7 + c * 0.3) * 0.55;
      row.push(clamp(Math.round(h), 0, 10));
    }
    data.push(row);
  }
  return data;
}

function presetIslands() {
  const n = 20;
  const data = [];
  const islands = [
    { r: 6, c: 6, radius: 4.6, height: 8 },
    { r: 12, c: 13, radius: 5.3, height: 10 },
    { r: 6, c: 15, radius: 2.8, height: 5 },
  ];
  for (let r = 0; r < n; r++) {
    const row = [];
    for (let c = 0; c < n; c++) {
      let h = 0;
      for (const island of islands) {
        const d = Math.hypot(r - island.r, c - island.c);
        if (d < island.radius) h = Math.max(h, (1 - d / island.radius) * island.height);
      }
      h += Math.sin(r * 0.9) * 0.35 + Math.cos(c * 0.8) * 0.3;
      row.push(clamp(Math.round(h), 0, 10));
    }
    data.push(row);
  }
  return data;
}

function presetAlpine() {
  const n = 18;
  const data = [];
  for (let r = 0; r < n; r++) {
    const row = [];
    for (let c = 0; c < n; c++) {
      const d = Math.max(Math.abs(r - 8.5), Math.abs(c - 8.5));
      let h = 10.5 - Math.max(0, d - 2.8) * 1.55;
      h += Math.sin(c * 0.72) * 0.8 + Math.cos(r * 0.66) * 0.7;
      row.push(clamp(Math.round(h), 0, 12));
    }
    data.push(row);
  }
  return data;
}

function presetSteps() {
  const n = 16;
  const data = [];
  for (let r = 0; r < n; r++) {
    const row = [];
    for (let c = 0; c < n; c++) row.push(clamp(Math.floor((r + c) / 2.4) - 2, 0, 10));
    data.push(row);
  }
  return data;
}

function presetFlat() {
  return Array.from({ length: 12 }, () => Array.from({ length: 12 }, () => 0));
}

function presetRiver() {
  const n = 18;
  const data = [];
  const ww = Array.from({ length: n }, () => Array(n).fill(false));
  for (let r = 0; r < n; r++) {
    const row = [];
    const center = 8.5 + Math.sin(r * 0.42) * 3.6 + Math.sin(r * 0.13) * 1.4;
    for (let c = 0; c < n; c++) {
      let h = 4.8 + Math.sin(c * 0.5 + r * 0.28) * 1.3 + Math.cos(r * 0.42 - c * 0.2) * 1.0;
      const d = Math.abs(c - center);
      if (d < 1.6) { ww[r][c] = true; h = 2.6; }
      else if (d < 2.5) h = Math.max(4, h);
      row.push(clamp(Math.round(h), 0, 10));
    }
    data.push(row);
  }
  return { data, water: ww };
}

function presetAirfield() {
  const n = 20;
  const data = [];
  const rw = Array.from({ length: n }, () => Array(n).fill(false));
  for (let r = 0; r < n; r++) {
    const row = [];
    for (let c = 0; c < n; c++) {
      let h = 3 + Math.sin(c * 0.52) * 1.1 + Math.cos(r * 0.44) * 0.9;
      if (r >= 6 && r <= 13 && c >= 6 && c <= 13) h = 3; // 中央平整台地
      row.push(clamp(Math.round(h), 0, 8));
    }
    data.push(row);
  }
  // 横向跑道：第 10 行，第 2~17 列，铺在台地同一高度
  for (let c = 2; c <= 17; c++) {
    rw[10][c] = true;
    data[10][c] = 3;
  }
  return { data, runway: rw };
}

function presetOut(fn) {
  const out = fn();
  if (out && Array.isArray(out.data)) return { data: out.data, runway: out.runway || null, water: out.water || null };
  return { data: out, runway: null, water: null };
}

const PRESETS = {
  airfield: presetAirfield,
  hills: presetHills,
  canyon: presetCanyon,
  islands: presetIslands,
  alpine: presetAlpine,
  river: presetRiver,
  steps: presetSteps,
  flat: presetFlat,
};

function findBestRunway() {
  let best = null;
  for (let r = 0; r < rows; r++) {
    let c = 0;
    while (c < cols) {
      if (!runway[r][c]) { c++; continue; }
      let c1 = c;
      while (c1 < cols && runway[r][c1]) c1++;
      const len = c1 - c;
      if (!best || len > best.len) best = { axis: 'x', r, c0: c, c1: c1 - 1, len };
      c = c1;
    }
  }
  for (let c = 0; c < cols; c++) {
    let r = 0;
    while (r < rows) {
      if (!runway[r][c]) { r++; continue; }
      let r1 = r;
      while (r1 < rows && runway[r1][c]) r1++;
      const len = r1 - r;
      if (!best || len > best.len) best = { axis: 'z', c, r0: r, r1: r1 - 1, len };
      r = r1;
    }
  }
  return best;
}

/* Aircraft */

const planeGroup = new THREE.Group();
scene.add(planeGroup);

const bodyMaterial = new THREE.MeshStandardMaterial({ color: 0xf1f5f7, roughness: 0.42, metalness: 0.22 });
const redMaterial = new THREE.MeshStandardMaterial({ color: 0xd94b48, roughness: 0.45, metalness: 0.2 });
const darkMaterial = new THREE.MeshStandardMaterial({ color: 0x1c2834, roughness: 0.55, metalness: 0.5 });
const glassMaterial = new THREE.MeshStandardMaterial({
  color: 0x8cd8ee,
  roughness: 0.08,
  metalness: 0.65,
  transparent: true,
  opacity: 0.78,
});

function addPart(geometry, material, position, rotation = [0, 0, 0], parent = planeGroup) {
  const mesh = new THREE.Mesh(geometry, material);
  mesh.position.set(...position);
  mesh.rotation.set(...rotation);
  parent.add(mesh);
  return mesh;
}

addPart(new THREE.CylinderGeometry(0.84, 0.68, 7.2, 14), bodyMaterial, [0, 0, 0], [Math.PI / 2, 0, 0]);
addPart(new THREE.ConeGeometry(0.68, 1.8, 14), bodyMaterial, [0, 0, -4.45], [-Math.PI / 2, 0, 0]);
addPart(new THREE.BoxGeometry(15.4, 0.2, 2.55), bodyMaterial, [0, 0.12, 0.1]);
addPart(new THREE.BoxGeometry(2.35, 0.22, 2.57), redMaterial, [-6.5, 0.12, 0.1]);
addPart(new THREE.BoxGeometry(2.35, 0.22, 2.57), redMaterial, [6.5, 0.12, 0.1]);
addPart(new THREE.SphereGeometry(1, 18, 12), glassMaterial, [0, 0.68, -0.55]).scale.set(0.68, 0.58, 1.3);
addPart(new THREE.BoxGeometry(5.5, 0.16, 1.35), bodyMaterial, [0, 0.27, 3.5]);
addPart(new THREE.BoxGeometry(0.16, 2.05, 1.32), redMaterial, [0, 1.18, 3.5]);

const propGroup = new THREE.Group();
propGroup.position.set(0, 0, -5.3);
planeGroup.add(propGroup);
addPart(new THREE.BoxGeometry(0.15, 3.3, 0.08), darkMaterial, [0, 0, 0], [0, 0, 0], propGroup);
addPart(new THREE.BoxGeometry(0.15, 3.3, 0.08), darkMaterial, [0, 0, 0], [0, 0, Math.PI / 2], propGroup);
addPart(new THREE.ConeGeometry(0.29, 0.7, 12), redMaterial, [0, 0, -0.38], [-Math.PI / 2, 0, 0], propGroup);

const propDisc = new THREE.Mesh(
  new THREE.CircleGeometry(1.72, 28),
  new THREE.MeshBasicMaterial({ color: 0x0f1c27, transparent: true, opacity: 0.11, side: THREE.DoubleSide, depthWrite: false })
);
propDisc.position.set(0, 0, -5.32);
planeGroup.add(propDisc);

const gearGroup = new THREE.Group();
planeGroup.add(gearGroup);
for (const side of [-1, 1]) {
  addPart(new THREE.BoxGeometry(0.09, 0.95, 0.09), darkMaterial, [side * 1.55, -0.62, 0.05], [0, 0, side * 0.22], gearGroup);
  addPart(new THREE.CylinderGeometry(0.38, 0.38, 0.26, 12), darkMaterial, [side * 1.68, -1.12, 0.05], [0, 0, Math.PI / 2], gearGroup);
}
addPart(new THREE.BoxGeometry(0.08, 0.7, 0.08), darkMaterial, [0, -0.55, 3.2], [0, 0, 0], gearGroup);
addPart(new THREE.CylinderGeometry(0.27, 0.27, 0.2, 10), darkMaterial, [0, -0.94, 3.2], [0, 0, Math.PI / 2], gearGroup);

const navRed = new THREE.MeshBasicMaterial({ color: 0xff4b3f });
const navGreen = new THREE.MeshBasicMaterial({ color: 0x5aff9e });
const navWhite = new THREE.MeshBasicMaterial({ color: 0xffffff });
const navLightRedMesh = addPart(new THREE.SphereGeometry(0.145, 8, 6), navRed, [-7.68, 0.16, 0.15]);
const navLightGreenMesh = addPart(new THREE.SphereGeometry(0.145, 8, 6), navGreen, [7.68, 0.16, 0.15]);
const navLightWhiteMesh = addPart(new THREE.SphereGeometry(0.12, 8, 6), navWhite, [0, 0.6, 3.68]);

planeGroup.traverse((obj) => {
  if (obj.isMesh) {
    obj.castShadow = true;
    obj.receiveShadow = false;
  }
});
propDisc.castShadow = false;

/* Flight state & simulation */

const state = {
  speed: 0,
  throttle: 0,
  velocity: new THREE.Vector3(0, 0, 0),
  controlPitch: 0,
  controlRoll: 0,
  crashed: false,
  onGround: true,
  mode: 'intro',
  gear: 1, // 0 收起，1 放下（动画值）
  gearTarget: 1,
  gearManualAt: 0,
  touchBrake: false,
  touchReverse: false,
};

let started = false;
let paused = false;
let autoPausedByEditor = false;
let cameraMode = 0;
let cameraSnap = true;
let elapsed = 0;
let lastFrame = performance.now();

const keys = new Set();
const pointerInput = { pitch: 0, roll: 0, active: false, id: null, startX: 0, startY: 0 };
const cameraOrbit = { yaw: 0, pitch: 0, active: false, id: null, startX: 0, startY: 0, baseYaw: 0, basePitch: 0 };
const wrapAngle = (a) => ((a + Math.PI) % (Math.PI * 2) + Math.PI * 2) % (Math.PI * 2) - Math.PI;
const camLook = new THREE.Vector3();
const cameraModes = ['追尾', '广角', '航拍'];
const camOffsets = [
  new THREE.Vector3(0, 4.2, 16.5),
  new THREE.Vector3(0, 11.5, 38),
  new THREE.Vector3(0, 34, 45),
];

const forwardVec = new THREE.Vector3();
const upVec = new THREE.Vector3();
const rightVec = new THREE.Vector3();
const desiredCam = new THREE.Vector3();
const desiredLook = new THREE.Vector3();
const targetVelocity = new THREE.Vector3();
const tempQuat = new THREE.Quaternion();
const axisX = new THREE.Vector3(1, 0, 0);
const axisY = new THREE.Vector3(0, 1, 0);
const axisZ = new THREE.Vector3(0, 0, 1);

function placeOnRunway() {
  const rw = findBestRunway();
  if (!rw) return false;
  const groundY = (rw.axis === 'x' ? heights[rw.r][rw.c0] : heights[rw.r0][rw.c]) * HEIGHT_UNIT;
  let x = 0, z = 0, heading = 0;
  if (rw.axis === 'x') {
    z = originZ + (rw.r + 0.5) * CELL;
    x = originX + rw.c0 * CELL + 14; // 跑道西端，朝东
    heading = -Math.PI / 2; // 东 090°
  } else {
    x = originX + (rw.c + 0.5) * CELL;
    z = originZ + rw.r0 * CELL + 14; // 跑道北端，朝南
    heading = Math.PI; // 南 180°
  }
  planeGroup.position.set(x, groundY + REST_OFFSET, z);
  planeGroup.quaternion.setFromAxisAngle(axisY, heading);
  state.speed = 0;
  state.throttle = 0;
  state.velocity.set(0, 0, 0);
  state.onGround = true;
  return true;
}

function resetFlight({ silent = false } = {}) {
  ui.crashOverlay.classList.add('hidden');
  ui.warn.classList.remove('show');

  const onRunway = placeOnRunway();
  if (!onRunway) {
    const spawnY = Math.max(maxTerrainHeight * HEIGHT_UNIT + 330, 440);
    planeGroup.position.set(0, spawnY, 180);
    planeGroup.quaternion.identity();
    state.speed = 82;
    state.throttle = 0.65;
    state.velocity.set(0, 0, -82);
    state.onGround = false;
  }

  state.controlPitch = 0;
  state.controlRoll = 0;
  state.crashed = false;
  state.mode = 'flight';
  state.gear = 1;
  state.gearTarget = 1;
  state.gearManualAt = 0;
  state.touchBrake = false;
  state.touchReverse = false;
  pointerInput.pitch = 0;
  pointerInput.roll = 0;
  cameraOrbit.yaw = 0;
  cameraOrbit.pitch = 0;
  cameraSnap = true;
  updatePauseUI();
  if (!silent) showToast(onRunway ? '已在跑道就位 · 加油门，达到 82 kts 后拉杆起飞' : '已重新起飞 · 目标空速 160 kts');
}

function crashFlight(reason) {
  if (state.crashed) return;
  state.crashed = true;
  state.onGround = false;
  state.speed *= 0.12;
  state.velocity.multiplyScalar(0.12);
  ui.crashReason.textContent = reason;
  ui.crashOverlay.classList.remove('hidden');
  ui.warn.classList.remove('show');
  ui.flash.classList.remove('show');
  void ui.flash.offsetWidth;
  ui.flash.classList.add('show');
  window.setTimeout(() => ui.flash.classList.remove('show'), 520);
}

function animateGear(dt) {
  state.gear = damp(state.gear, state.gearTarget, 3.0, dt);
  const t = 1 - state.gear; // 0=放下, 1=收起
  gearGroup.position.y = t * 1.9;
  gearGroup.rotation.x = t * 0.55;
  gearGroup.scale.setScalar(1 - t * 0.22);
}

function updateGearAuto(agl, overRunway) {
  if (performance.now() - state.gearManualAt < 4500) return;
  if (state.onGround) { state.gearTarget = 1; return; }
  if (agl < 55) state.gearTarget = 1;
  else if (overRunway && agl < 92 && state.speed < 98) state.gearTarget = 1;
  else if (agl > 150 && state.speed > 95) state.gearTarget = 0;
}

function toggleGear() {
  if (!started || state.crashed) return;
  if (state.onGround) {
    state.gearTarget = 1;
    showToast('地面请保持起落架放下');
    return;
  }
  state.gearTarget = state.gearTarget > 0.5 ? 0 : 1;
  state.gearManualAt = performance.now();
  showToast(state.gearTarget ? '起落架 放下' : '起落架 收起');
}

function stepAirborne(dt, targetPitch, kYaw) {
  if (Math.abs(state.controlPitch) > 0.002) {
    tempQuat.setFromAxisAngle(axisX, state.controlPitch * 0.95 * dt);
    planeGroup.quaternion.multiply(tempQuat);
  }
  if (Math.abs(state.controlRoll) > 0.002) {
    tempQuat.setFromAxisAngle(axisZ, -state.controlRoll * 2.15 * dt);
    planeGroup.quaternion.multiply(tempQuat);
  }
  if (kYaw !== 0) {
    tempQuat.setFromAxisAngle(axisY, kYaw * 0.55 * dt);
    planeGroup.quaternion.multiply(tempQuat);
  }
  planeGroup.quaternion.normalize();

  forwardVec.set(0, 0, -1).applyQuaternion(planeGroup.quaternion);
  upVec.set(0, 1, 0).applyQuaternion(planeGroup.quaternion);
  rightVec.set(1, 0, 0).applyQuaternion(planeGroup.quaternion);
  if (upVec.y > 0.08) {
    const bankRight = -rightVec.y;
    tempQuat.setFromAxisAngle(axisY, -bankRight * 0.74 * dt);
    planeGroup.quaternion.premultiply(tempQuat);
  }
  forwardVec.set(0, 0, -1).applyQuaternion(planeGroup.quaternion);

  const thrust = 36 * state.throttle;
  const drag = 0.00147 * state.speed * state.speed;
  state.speed += (thrust - drag - forwardVec.y * 9.81 * 0.92) * dt;
  state.speed = clamp(state.speed, 26, 178);

  targetVelocity.copy(forwardVec).multiplyScalar(state.speed);
  state.velocity.lerp(targetVelocity, 1 - Math.exp(-3.4 * dt));
  planeGroup.position.addScaledVector(state.velocity, dt);
}

function stepGround(dt, targetPitch, kYaw, ground, overRunway) {
  // 方向舵转向（速度越快越有效）
  const steerFactor = clamp(state.speed / 7, 0, 1);
  if (Math.abs(kYaw) > 0.001) {
    tempQuat.setFromAxisAngle(axisY, kYaw * 1.35 * steerFactor * dt);
    planeGroup.quaternion.multiply(tempQuat);
  }
  // 改平坡度
  upVec.set(0, 1, 0).applyQuaternion(planeGroup.quaternion);
  rightVec.set(1, 0, 0).applyQuaternion(planeGroup.quaternion);
  const bank = Math.atan2(-rightVec.y, upVec.y);
  if (Math.abs(bank) > 0.001) {
    tempQuat.setFromAxisAngle(axisZ, bank * 4 * dt);
    planeGroup.quaternion.multiply(tempQuat);
  }
  // 俯仰：允许拉杆抬轮，否则自动改平
  const gp = clamp(targetPitch, -0.2, 1);
  if (Math.abs(gp) > 0.002) {
    tempQuat.setFromAxisAngle(axisX, gp * 0.9 * dt);
    planeGroup.quaternion.multiply(tempQuat);
  }
  forwardVec.set(0, 0, -1).applyQuaternion(planeGroup.quaternion);
  const pitchAng = Math.asin(clamp(forwardVec.y, -1, 1));
  if (gp < 0.05 && Math.abs(pitchAng) > 0.001) {
    tempQuat.setFromAxisAngle(axisX, -pitchAng * 2.4 * dt);
    planeGroup.quaternion.multiply(tempQuat);
  }
  planeGroup.quaternion.normalize();
  forwardVec.set(0, 0, -1).applyQuaternion(planeGroup.quaternion);

  // 地面速度：推力 / 反推 - 滚动摩擦 - 气动阻力 - 刹车
  const brakeOn = state.touchBrake || keys.has('KeyB');
  const reverseOn = state.touchReverse || keys.has('KeyX');
  let thrust = 36 * state.throttle;
  if (brakeOn) thrust = 0;
  else if (reverseOn) thrust = -24;
  const dir = Math.sign(state.speed);
  const friction = overRunway ? 0.55 : 3.6;
  const drag = 0.00147 * state.speed * Math.abs(state.speed);
  state.speed += (thrust - friction * dir - drag) * dt;
  if (brakeOn) {
    const decel = 13 * dt;
    state.speed -= Math.sign(state.speed) * Math.min(Math.abs(state.speed), decel);
  }
  state.speed = clamp(state.speed, -19, 178);
  if (!reverseOn && Math.abs(state.speed) < 0.35) state.speed = 0;

  state.velocity.set(forwardVec.x * state.speed, 0, forwardVec.z * state.speed);
  planeGroup.position.addScaledVector(state.velocity, dt);

  if (isWaterAt(planeGroup.position.x, planeGroup.position.z)) {
    crashFlight('滑进了水域。水面上无法滑行，绕开河流/湖泊或在高度图中调整。');
    return;
  }

  const newGround = getGroundHeight(planeGroup.position.x, planeGroup.position.z);
  if (Math.abs(newGround - ground) > 3.2 && state.speed > 14) {
    crashFlight('冲出跑道撞上地形。拉起复飞，或对准跑道再降落。');
    return;
  }
  planeGroup.position.y = newGround + REST_OFFSET;

  // 达到抬轮速度且拉杆 → 离地
  if (gp > 0.06 && state.speed > ROTATION_SPEED) {
    state.onGround = false;
    state.velocity.set(forwardVec.x * state.speed, state.speed * 0.05 + 2.5, forwardVec.z * state.speed);
    showToast('离地！按 G 可收起落架');
  }
}

function handleContact() {
  if (state.crashed || state.onGround) return;
  const cell = cellAt(planeGroup.position.x, planeGroup.position.z);
  const ground = cell ? heights[cell.r][cell.c] * HEIGHT_UNIT : SEA_LEVEL;
  const agl = planeGroup.position.y - ground;
  if (agl > REST_OFFSET + 0.35) return;
  // 刚离地仍在爬升时不算接地，避免抬轮瞬间被判为超速重着陆
  if (state.velocity.y > 1.5) return;

  const gearDown = state.gear > 0.5;
  const overRunway = !!cell && !!runway[cell.r][cell.c];
  const overWater = !!cell && !!water[cell.r][cell.c];
  const overSea = !cell;
  const vs = state.velocity.y;

  if (overSea) {
    crashFlight('你坠入了海面。拉起复飞，或在高度图中加入跑道。');
    return;
  }
  if (overWater) {
    crashFlight('你坠入了水域。水面不能降落，绕开河流/湖泊再进场。');
    return;
  }
  const safeRunway = gearDown && overRunway && Math.abs(vs) < 14 && state.speed < 96;
  const softGrass = gearDown && !overRunway && state.speed < 26 && Math.abs(vs) < 7;
  if (safeRunway || softGrass) {
    state.onGround = true;
    forwardVec.set(0, 0, -1).applyQuaternion(planeGroup.quaternion);
    state.velocity.set(forwardVec.x * state.speed, 0, forwardVec.z * state.speed);
    planeGroup.position.y = ground + REST_OFFSET;
    showToast(safeRunway ? '已接地 · 收油门减速滑跑' : '草地低速接地 · 滑行减速');
    return;
  }
  let reason;
  if (!gearDown) reason = '起落架未放下，机腹擦地。按 R 重试，降落前先放起落架。';
  else if (!overRunway) reason = '你在非跑道区域接地。对准跑道再降落。';
  else if (Math.abs(vs) >= 14) reason = '下降率过大，重着陆坠毁。';
  else reason = '接地速度过高，冲出跑道坠毁。';
  crashFlight(reason);
}

function updateFlight(dt) {
  const kPitch = (keys.has('KeyS') || keys.has('ArrowDown') ? 1 : 0) - (keys.has('KeyW') || keys.has('ArrowUp') ? 1 : 0);
  const kRoll = (keys.has('KeyD') || keys.has('ArrowRight') ? 1 : 0) - (keys.has('KeyA') || keys.has('ArrowLeft') ? 1 : 0);
  const kYaw = (keys.has('KeyQ') ? 1 : 0) - (keys.has('KeyE') ? 1 : 0);

  const targetPitch = clamp(kPitch + pointerInput.pitch, -1, 1);
  const targetRoll = clamp(kRoll + pointerInput.roll, -1, 1);
  state.controlPitch = damp(state.controlPitch, targetPitch, 8, dt);
  state.controlRoll = damp(state.controlRoll, targetRoll, 9, dt);

  if (keys.has('ShiftLeft') || keys.has('ShiftRight')) state.throttle += 0.42 * dt;
  if (keys.has('ControlLeft') || keys.has('ControlRight')) state.throttle -= 0.42 * dt;
  state.throttle = clamp(state.throttle, 0, 1);

  const overRunway = isRunwayAt(planeGroup.position.x, planeGroup.position.z);
  const ground = getGroundHeight(planeGroup.position.x, planeGroup.position.z);
  updateGearAuto(planeGroup.position.y - ground, overRunway);
  animateGear(dt);

  if (state.onGround) stepGround(dt, targetPitch, kYaw, ground, overRunway);
  else stepAirborne(dt, targetPitch, kYaw);

  propGroup.rotation.z += (8 + state.throttle * 58) * dt;
  propDisc.material.opacity = 0.05 + state.throttle * 0.15;

  const blink = Math.sin(elapsed * 3.2) > 0.55;
  navLightRedMesh.visible = blink;
  navLightGreenMesh.visible = blink;
  navLightWhiteMesh.visible = !blink;

  handleContact();
}

/* Input */

function isTypingTarget(target) {
  return target instanceof HTMLElement && (target.tagName === 'TEXTAREA' || target.tagName === 'INPUT');
}

window.addEventListener('keydown', (e) => {
  if (isTypingTarget(e.target)) return;
  if (['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Space'].includes(e.code)) e.preventDefault();
  keys.add(e.code);
  if (e.repeat) return;
  if (e.code === 'KeyP') togglePause();
  if (e.code === 'KeyR') {
    resetFlight();
    if (!started) beginFlight();
  }
  if (e.code === 'KeyC') cycleCamera();
  if (e.code === 'KeyT') toggleEditor();
  if (e.code === 'KeyG') toggleGear();
  if (e.code === 'Escape') closeEditor();
});

window.addEventListener('keyup', (e) => keys.delete(e.code));
window.addEventListener('blur', () => {
  keys.clear();
  pointerInput.pitch = 0;
  pointerInput.roll = 0;
  cameraOrbit.active = false;
  cameraOrbit.id = null;
  ui.canvas.classList.remove('dragging');
});

ui.canvas.addEventListener('pointerdown', (e) => {
  if (!started || paused || state.crashed) return;
  cameraOrbit.active = true;
  cameraOrbit.id = e.pointerId;
  cameraOrbit.startX = e.clientX;
  cameraOrbit.startY = e.clientY;
  cameraOrbit.baseYaw = cameraOrbit.yaw;
  cameraOrbit.basePitch = cameraOrbit.pitch;
  ui.canvas.classList.add('dragging');
  ui.canvas.setPointerCapture?.(e.pointerId);
});

ui.canvas.addEventListener('pointermove', (e) => {
  if (!cameraOrbit.active || e.pointerId !== cameraOrbit.id) return;
  const dx = e.clientX - cameraOrbit.startX;
  const dy = e.clientY - cameraOrbit.startY;
  cameraOrbit.yaw = wrapAngle(cameraOrbit.baseYaw - dx * 0.006);
  cameraOrbit.pitch = clamp(cameraOrbit.basePitch + dy * 0.0045, -0.5, 1.35);
});

function releasePointer() {
  if (!cameraOrbit.active) return;
  cameraOrbit.active = false;
  cameraOrbit.id = null;
  ui.canvas.classList.remove('dragging');
}

ui.canvas.addEventListener('pointerup', releasePointer);
ui.canvas.addEventListener('pointercancel', releasePointer);
window.addEventListener('pointerup', releasePointer);

/* Camera */

const camUpTarget = new THREE.Vector3();
const camTemp = new THREE.Vector3();
const orbitQuat = new THREE.Quaternion();
const orbitAxis = new THREE.Vector3();

function updateCamera(dt) {
  forwardVec.set(0, 0, -1).applyQuaternion(planeGroup.quaternion);
  upVec.set(0, 1, 0).applyQuaternion(planeGroup.quaternion);
  rightVec.set(1, 0, 0).applyQuaternion(planeGroup.quaternion);

  if (!started || state.mode === 'intro') {
    const angle = elapsed * 0.16 + 0.75;
    const radius = 44;
    desiredCam.set(
      planeGroup.position.x + Math.cos(angle) * radius,
      planeGroup.position.y + 8.5 + Math.sin(elapsed * 0.38) * 2.4,
      planeGroup.position.z + Math.sin(angle) * radius
    );
    desiredLook.copy(planeGroup.position).add(camTemp.set(0, 0.5, 0));
    if (cameraSnap) {
      camera.position.copy(desiredCam);
      camLook.copy(desiredLook);
      cameraSnap = false;
    } else {
      camera.position.lerp(desiredCam, 1 - Math.exp(-2.2 * dt));
      camLook.lerp(desiredLook, 1 - Math.exp(-2.6 * dt));
    }
    camUpTarget.copy(WORLD_UP);
    camera.up.lerp(camUpTarget, 1 - Math.exp(-3 * dt)).normalize();
    camera.lookAt(camLook);
    return;
  }

  const orbitAmount = clamp(Math.abs(cameraOrbit.yaw) / 0.7 + cameraOrbit.pitch / 0.5, 0, 1);

  camTemp.copy(camOffsets[cameraMode]).applyQuaternion(planeGroup.quaternion);
  if (Math.abs(cameraOrbit.yaw) > 0.0001 || Math.abs(cameraOrbit.pitch) > 0.0001) {
    orbitQuat.setFromAxisAngle(WORLD_UP, cameraOrbit.yaw);
    camTemp.applyQuaternion(orbitQuat);
    orbitAxis.set(1, 0, 0).applyQuaternion(orbitQuat);
    orbitQuat.setFromAxisAngle(orbitAxis, -cameraOrbit.pitch);
    camTemp.applyQuaternion(orbitQuat);
  }
  desiredCam.copy(camTemp).add(planeGroup.position);
  desiredCam.z += state.speed * 0.028 * (1 - orbitAmount);
  const cameraGround = getGroundHeight(desiredCam.x, desiredCam.z);
  if (desiredCam.y < cameraGround + 7) desiredCam.y = cameraGround + 7;

  if (cameraSnap) {
    camera.position.copy(desiredCam);
    cameraSnap = false;
  } else {
    camera.position.lerp(desiredCam, 1 - Math.exp(-5.2 * dt));
  }

  const baseLook = cameraMode === 2 ? 4 : 22 + state.speed * 0.09;
  const lookAhead = THREE.MathUtils.lerp(baseLook, 2.5, orbitAmount);
  const lookLift = (cameraMode === 2 ? 0 : 2.4) * (1 - orbitAmount);
  desiredLook.copy(planeGroup.position).addScaledVector(forwardVec, lookAhead).addScaledVector(upVec, lookLift);
  camLook.lerp(desiredLook, 1 - Math.exp(-7 * dt));

  const upBlend = cameraMode === 0 ? 0.32 : cameraMode === 1 ? 0.18 : 0.06;
  camUpTarget.copy(upVec).lerp(WORLD_UP, 1 - upBlend);
  if (orbitAmount > 0) camUpTarget.lerp(WORLD_UP, orbitAmount * 0.7);
  camUpTarget.normalize();
  camera.up.lerp(camUpTarget, 1 - Math.exp(-5 * dt)).normalize();
  camera.lookAt(camLook);
}

function cycleCamera() {
  cameraMode = (cameraMode + 1) % cameraModes.length;
  ui.camMode.textContent = cameraModes[cameraMode];
  showToast(`视角 · ${cameraModes[cameraMode]}`);
}

/* HUD */

const COMPASS_PPD = 3.35;

function buildCompass() {
  const track = ui.compassTrack;
  track.innerHTML = '';
  track.style.width = `${720 * COMPASS_PPD}px`;

  for (let deg = -180; deg <= 540; deg += 15) {
    const normalized = ((deg % 360) + 360) % 360;
    const item = document.createElement('div');
    item.className = 'compass-item';
    item.style.left = `${(deg + 180) * COMPASS_PPD}px`;

    const tick = document.createElement('i');
    tick.className = 'tick';
    item.appendChild(tick);

    if (normalized % 30 === 0) {
      const label = document.createElement('span');
      if (normalized % 90 === 0) {
        item.classList.add('cardinal');
        label.textContent = ['N', 'E', 'S', 'W'][normalized / 90];
      } else {
        item.classList.add('major');
        label.textContent = String(normalized / 10).padStart(2, '0');
      }
      item.appendChild(label);
    }
    track.appendChild(item);
  }
}

let lastMinimapDraw = 0;
const miniCtx = ui.minimap.getContext('2d');

function minimapColor(h, isRunway, isWater) {
  if (isRunway) return '#2b2f36';
  if (isWater) return '#2f6f95';
  if (h <= 0) return '#547b59';
  if (h <= 2) return '#648b58';
  if (h <= 4) return '#7b9658';
  if (h <= 6) return '#9a8c5b';
  if (h <= 8) return '#8d7c66';
  if (h <= 10) return '#a49b91';
  return '#d8e4e5';
}

function drawMinimap() {
  const W = ui.minimap.width;
  const H = ui.minimap.height;
  const pad = 24;
  miniCtx.clearRect(0, 0, W, H);

  const bg = miniCtx.createLinearGradient(0, 0, W, H);
  bg.addColorStop(0, '#0c2833');
  bg.addColorStop(1, '#07161f');
  miniCtx.fillStyle = bg;
  miniCtx.fillRect(0, 0, W, H);
  if (!rows || !cols) return;

  const scale = Math.min((W - pad * 2) / cols, (H - pad * 2) / rows);
  const mapW = cols * scale;
  const mapH = rows * scale;
  const ox = (W - mapW) / 2;
  const oy = (H - mapH) / 2;

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      miniCtx.fillStyle = minimapColor(heights[r][c], runway[r][c], water[r][c]);
      miniCtx.fillRect(ox + c * scale, oy + r * scale, scale + 0.5, scale + 0.5);
    }
  }

  // 跑道中线（白色）
  miniCtx.strokeStyle = 'rgba(240,246,250,0.85)';
  miniCtx.lineWidth = Math.max(1, scale * 0.12);
  for (let r = 0; r < rows; r++) {
    let c = 0;
    while (c < cols) {
      if (!runway[r][c]) { c++; continue; }
      let c1 = c;
      while (c1 < cols && runway[r][c1]) c1++;
      miniCtx.beginPath();
      miniCtx.moveTo(ox + c * scale + scale / 2, oy + (r + 0.5) * scale);
      miniCtx.lineTo(ox + (c1 - 1) * scale + scale / 2, oy + (r + 0.5) * scale);
      miniCtx.stroke();
      c = c1;
    }
  }
  for (let c = 0; c < cols; c++) {
    let r = 0;
    while (r < rows) {
      if (!runway[r][c]) { r++; continue; }
      let r1 = r;
      while (r1 < rows && runway[r1][c]) r1++;
      miniCtx.beginPath();
      miniCtx.moveTo(ox + (c + 0.5) * scale, oy + r * scale + scale / 2);
      miniCtx.lineTo(ox + (c + 0.5) * scale, oy + (r1 - 1) * scale + scale / 2);
      miniCtx.stroke();
      r = r1;
    }
  }

  miniCtx.strokeStyle = 'rgba(141, 234, 255, 0.18)';
  miniCtx.lineWidth = 1;
  miniCtx.strokeRect(ox, oy, mapW, mapH);

  const rawX = ox + ((planeGroup.position.x - originX) / CELL) * scale;
  const rawY = oy + ((planeGroup.position.z - originZ) / CELL) * scale;
  const px = clamp(rawX, 7, W - 7);
  const py = clamp(rawY, 7, H - 7);
  const heading = Math.atan2(forwardVec.x, -forwardVec.z);

  miniCtx.save();
  miniCtx.translate(px, py);
  miniCtx.rotate(heading);
  miniCtx.shadowColor = 'rgba(141, 234, 255, 0.9)';
  miniCtx.shadowBlur = 10;
  miniCtx.fillStyle = '#bff6ff';
  miniCtx.beginPath();
  miniCtx.moveTo(0, -9);
  miniCtx.lineTo(6.2, 7);
  miniCtx.lineTo(0, 3.6);
  miniCtx.lineTo(-6.2, 7);
  miniCtx.closePath();
  miniCtx.fill();
  miniCtx.restore();

  miniCtx.strokeStyle = 'rgba(141, 234, 255, 0.32)';
  miniCtx.lineWidth = 1;
  miniCtx.beginPath();
  miniCtx.arc(px, py, 12, 0, Math.PI * 2);
  miniCtx.stroke();
}

function updateHUD() {
  forwardVec.set(0, 0, -1).applyQuaternion(planeGroup.quaternion);
  upVec.set(0, 1, 0).applyQuaternion(planeGroup.quaternion);
  rightVec.set(1, 0, 0).applyQuaternion(planeGroup.quaternion);

  const heading = (Math.atan2(forwardVec.x, -forwardVec.z) * 180) / Math.PI;
  const headingNorm = (heading + 360) % 360;
  const pitch = (Math.asin(clamp(forwardVec.y, -1, 1)) * 180) / Math.PI;
  const bank = (Math.atan2(-rightVec.y, upVec.y) * 180) / Math.PI;

  ui.headingVal.textContent = String(Math.round(headingNorm) % 360).padStart(3, '0');
  ui.compassTrack.style.transform = `translate3d(${ui.compassWrap.clientWidth / 2 - (headingNorm + 180) * COMPASS_PPD}px, 0, 0)`;

  const speedKmh = Math.abs(state.speed) * 3.6;
  const speedKts = speedKmh / 1.852;
  const altitude = Math.max(0, planeGroup.position.y - SEA_LEVEL);
  const ground = getGroundHeight(planeGroup.position.x, planeGroup.position.z);
  const agl = Math.max(0, planeGroup.position.y - ground);
  const vs = state.velocity.y;

  ui.speedVal.textContent = Math.round(speedKts);
  ui.speedSub.textContent = `${Math.round(speedKmh)} km/h`;
  ui.speedBar.style.width = `${clamp((speedKts / 160) * 100, 0, 100)}%`;
  ui.altVal.textContent = Math.round(altitude * 3.28084);
  ui.altSub.textContent = `${Math.round(altitude)} m`;
  ui.altBar.style.width = `${clamp((altitude / 1800) * 100, 0, 100)}%`;
  ui.aglVal.textContent = `AGL ${Math.round(agl * 3.28084)} ft`;
  ui.aglM.textContent = `${Math.round(agl)} m`;
  ui.vsVal.textContent = `VS ${vs >= 0 ? '+' : ''}${(vs * 1.943844).toFixed(1)} kts`;
  ui.vsMs.textContent = `${vs >= 0 ? '+' : ''}${vs.toFixed(1)} m/s`;
  ui.gsVal.textContent = `${Math.round(Math.hypot(state.velocity.x, state.velocity.z) * 1.943844)}`;
  ui.throttleBar.style.width = `${state.throttle * 100}%`;
  ui.throttleVal.textContent = `${Math.round(state.throttle * 100)}%`;
  ui.camMode.textContent = cameraModes[cameraMode];

  ui.horizon.style.transform = `translate(-50%, -50%) translateY(${pitch * 4.6}px) rotate(${-bank}deg)`;

  // 起落架状态
  if (ui.gearVal) {
    const g = state.gear;
    let label, cls;
    if (g > 0.92) { label = 'DOWN'; cls = 'down'; }
    else if (g < 0.08) { label = 'UP'; cls = 'up'; }
    else { label = state.gearTarget > 0.5 ? '↓…' : '↑…'; cls = 'moving'; }
    ui.gearVal.textContent = label;
    ui.gearVal.className = `gear-val ${cls}`;
  }

  // 阶段提示
  if (ui.phaseHint) {
    let text = '';
    if (state.onGround && started) {
      text = state.speed < ROTATION_SPEED ? '地面滑跑 · 加油门至 82 kts 后拉杆起飞' : '已达抬轮速度 · 拉杆 (S) 离地';
    } else if (!state.onGround && !state.crashed && agl < 95) {
      text = state.gear > 0.5 ? '进近着陆 · 对准跑道，控制下降率' : '高度过低 · 放下起落架 (G) 准备着陆';
    }
    ui.phaseHint.textContent = text;
    ui.phaseHint.classList.toggle('show', Boolean(text));
  }

  let warning = '';
  if (started && !paused && !state.crashed && !state.onGround) {
    if (agl < 55) {
      warning = state.gear > 0.5 ? 'PULL UP' : 'GEAR DOWN';
    } else if (state.speed < 38) warning = 'STALL';
  }
  ui.warn.textContent = warning || 'PULL UP';
  ui.warn.classList.toggle('show', Boolean(warning));

  // 触屏控件同步
  if (touchUi) {
    touchUi.fill.style.height = `${state.throttle * 100}%`;
    touchUi.num.textContent = `${Math.round(state.throttle * 100)}%`;
    touchUi.gear.textContent = '起落架(G)';
    touchUi.gear.classList.toggle('down', state.gear > 0.5);
  }

  if (elapsed - lastMinimapDraw > 0.09) {
    lastMinimapDraw = elapsed;
    drawMinimap();
  }
}

/* Misc UI */

let toastTimer = 0;

function showToast(message) {
  ui.toast.textContent = message;
  ui.toast.classList.add('show');
  window.clearTimeout(toastTimer);
  toastTimer = window.setTimeout(() => ui.toast.classList.remove('show'), 2300);
}

const pauseIcon = ui.pauseBtn?.querySelector('.ico-pause');
const playIcon = ui.pauseBtn?.querySelector('.ico-play');

function updatePauseUI() {
  const showPaused = paused && started && !state.crashed;
  ui.pauseBtn?.classList.toggle('active', showPaused);
  ui.pauseBadge.classList.toggle('hidden', !showPaused);
  pauseIcon?.classList.toggle('hidden', showPaused);
  playIcon?.classList.toggle('hidden', !showPaused);
}

function togglePause() {
  if (!started || state.crashed) return;
  paused = !paused;
  autoPausedByEditor = false;
  updatePauseUI();
  showToast(paused ? '飞行已暂停' : '继续飞行');
}

function beginFlight() {
  if (started) return;
  started = true;
  paused = false;
  autoPausedByEditor = false;
  state.mode = 'flight';
  cameraSnap = true;
  ui.intro.classList.add('hidden');
  updatePauseUI();
  window.setTimeout(() => showToast('Shift 加油门 · 达到 82 kts 后 S 拉杆起飞 · G 收放起落架'), 500);
}

/* Editor */

function setEditorMessage(message, type = '') {
  ui.editorMsg.textContent = message;
  ui.editorMsg.className = `editor-msg${type ? ` ${type}` : ''}`;
}

function applyEditorTerrain({ quiet = false } = {}) {
  let parsed;
  try {
    parsed = parseTerrainText(ui.terrainInput.value);
  } catch (error) {
    setEditorMessage(error.message, 'error');
    return false;
  }

  rebuildTerrain(parsed.data, parsed.runway, parsed.water);
  ui.terrainInput.value = heightsToText(heights, runway, water);

  let lifted = false;
  if (started) {
    const ground = getGroundHeight(planeGroup.position.x, planeGroup.position.z);
    if (state.onGround) {
      planeGroup.position.y = ground + REST_OFFSET;
    } else {
      const safeY = ground + 110;
      if (planeGroup.position.y < safeY) {
        planeGroup.position.y = safeY;
        state.velocity.y = Math.max(0, state.velocity.y);
        state.speed = Math.max(state.speed, 72);
        lifted = true;
      }
    }
  }

  const notes = [];
  if (parsed.ragged) notes.push('已自动补齐短行');
  if (parsed.clamped) notes.push('超范围数字已限制在 0–24');
  if (lifted) notes.push('飞机已抬升到安全高度');
  if (!notes.length) notes.push('已生成');
  const rwCount = parsed.runway.reduce((n, row) => n + row.filter(Boolean).length, 0);
  const wtCount = parsed.water.reduce((n, row) => n + row.filter(Boolean).length, 0);
  const rwNote = rwCount ? ` · 含 ${rwCount} 格跑道` : '';
  const wtNote = wtCount ? ` · ${wtCount} 格水域` : '';
  setEditorMessage(`${notes.join(' · ')} · ${cols} × ${rows} 格 · 最高 ${maxTerrainHeight} 格${rwNote}${wtNote}`, 'ok');
  if (!quiet) showToast(`地形已更新 · ${cols} × ${rows} 格${rwNote}${wtNote}`);
  return true;
}

function pad2(n) {
  return String(n).padStart(2, '0');
}

function terrainFileName() {
  const d = new Date();
  const stamp = `${d.getFullYear()}${pad2(d.getMonth() + 1)}${pad2(d.getDate())}${pad2(d.getHours())}${pad2(d.getMinutes())}${pad2(d.getSeconds())}`;
  return `Terraflight-test-${stamp}-saving.json`;
}

/* 导出当前已应用的地形为 JSON */
function exportTerrainJSON() {
  if (!heights || !heights.length || !heights[0] || !heights[0].length) {
    setEditorMessage('当前没有可导出的地形。', 'error');
    return;
  }
  const text = heightsToText(heights, runway, water);
  const payload = {
    format: 'terraflight-test-terrain',
    version: 1,
    exportedAt: new Date().toISOString(),
    cols,
    rows,
    maxHeight: MAX_HEIGHT,
    cellSize: CELL,
    heightUnit: HEIGHT_UNIT,
    data: heights.map((row) => row.slice()),
    runway: runway.map((row) => row.slice()),
    water: water.map((row) => row.slice()),
    text,
  };
  const json = JSON.stringify(payload, null, 2);
  const blob = new Blob([json], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = terrainFileName();
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
  setEditorMessage(`已导出高度图（${cols} × ${rows} 格）：${a.download}`, 'ok');
}

/* 从 JSON 文件导入高度图 */
function pickTerrainText(payload) {
  if (!payload || typeof payload !== 'object') return '';
  for (const key of ['text', 'terrainText', 'content', 'raw']) {
    const v = payload[key];
    if (typeof v === 'string' && v.trim()) return v;
  }
  return '';
}

function pickTerrainGrid(payload) {
  const candidates = [];
  if (Array.isArray(payload) && payload.length && Array.isArray(payload[0])) candidates.push(payload);
  if (payload && typeof payload === 'object') {
    for (const key of ['data', 'heights', 'height', 'grid', 'map', 'heightmap', 'terrain', 'rows', 'cells']) {
      const v = payload[key];
      if (Array.isArray(v) && v.length && Array.isArray(v[0])) candidates.push(v);
    }
  }
  if (!candidates.length) return null;
  return candidates[0].map((row) => row.map((cell) => {
    const n = Number(cell);
    return Number.isFinite(n) ? Math.round(n) : 0;
  }));
}

function importTerrainJSON(file) {
  if (!file) return;
  const reader = new FileReader();
  reader.onload = () => {
    try {
      let payload;
      try {
        payload = JSON.parse(String(reader.result));
      } catch (e) {
        throw new Error('不是有效的 JSON 文件');
      }
      let finalText = pickTerrainText(payload);
      if (!finalText) {
        const data = pickTerrainGrid(payload);
        if (!data) throw new Error('未找到高度数据（需要 data / heights / grid 等二维数组，或 text 文本）');
        const rw = payload && Array.isArray(payload.runway) ? payload.runway : null;
        const ww = payload && Array.isArray(payload.water) ? payload.water : null;
        finalText = heightsToText(data, rw, ww);
      }
      ui.terrainInput.value = finalText;
      const ok = applyEditorTerrain({ quiet: true });
      if (ok) {
        showToast(`已导入高度图 · ${cols} × ${rows} 格`);
        setEditorMessage(`已导入 ${file.name} · ${cols} × ${rows} 格`, 'ok');
      }
    } catch (e) {
      setEditorMessage(`导入失败：${e.message}。`, 'error');
    } finally {
      ui.terrainFileInput.value = '';
    }
  };
  reader.onerror = () => {
    setEditorMessage('读取文件失败，请重试。', 'error');
    ui.terrainFileInput.value = '';
  };
  reader.readAsText(file);
}

function openEditor() {
  if (!started) return;
  document.body.classList.add('editor-open');
  if (!paused && !state.crashed) {
    paused = true;
    autoPausedByEditor = true;
    updatePauseUI();
  }
}

function closeEditor() {
  if (!document.body.classList.contains('editor-open')) return;
  document.body.classList.remove('editor-open');
  if (autoPausedByEditor) {
    autoPausedByEditor = false;
    paused = false;
    updatePauseUI();
  }
}

function toggleEditor() {
  if (!started || state.crashed) return;
  if (document.body.classList.contains('editor-open')) closeEditor();
  else openEditor();
}

ui.startBtn.addEventListener('click', beginFlight);
ui.pauseBtn?.addEventListener('click', togglePause);
ui.cameraBtn?.addEventListener('click', cycleCamera);
ui.resetBtn?.addEventListener('click', () => {
  if (!started) beginFlight();
  resetFlight();
});
ui.gearBtn?.addEventListener('click', toggleGear);
ui.editorBtn?.addEventListener('click', toggleEditor);
ui.editorClose.addEventListener('click', closeEditor);
ui.panelScrim.addEventListener('click', closeEditor);
ui.applyBtn.addEventListener('click', () => applyEditorTerrain());
ui.exportBtn.addEventListener('click', exportTerrainJSON);
/* 兜底 + 诊断：真实点击其实直接命中透明覆盖在按钮上的原生文件框（见 #terrainFileInput），
   不依赖此行；此行仅用于键盘/程序化触发，并在点击后写入可见状态，便于排查“不弹框”。 */
ui.importBtn.addEventListener('click', () => {
  setEditorMessage('正在唤起文件选择器…若未弹出，请直接将 JSON 文件拖入此面板。', 'info');
  try {
    ui.terrainFileInput.click();
  } catch (e) {
    /* 忽略：透明覆盖层会接住真实点击 */
  }
});
/* 真实点击落在透明覆盖的原生文件框上时触发，用于确认“点击已命中原生控件”。
   若看到此消息但对话框仍未弹出，说明是浏览器侧拦截了文件选择。 */
ui.terrainFileInput.addEventListener('click', () => {
  setEditorMessage('已触发文件选择，请在弹出的对话框中选择 JSON 文件。', 'info');
});
ui.terrainFileInput.addEventListener('change', (event) => {
  const file = event.target.files && event.target.files[0];
  if (file) importTerrainJSON(file);
});

/* 拖拽 JSON 到编辑器也可导入（文件选择器的备选路径） */
ui.editorPanel.addEventListener('dragover', (event) => {
  event.preventDefault();
});
ui.editorPanel.addEventListener('drop', (event) => {
  event.preventDefault();
  const file = event.dataTransfer && event.dataTransfer.files && event.dataTransfer.files[0];
  if (file) importTerrainJSON(file);
});

ui.presets.addEventListener('click', (event) => {
  const button = event.target.closest('button[data-preset]');
  if (!button) return;
  const preset = PRESETS[button.dataset.preset];
  if (!preset) return;
  const out = presetOut(preset);
  rebuildTerrain(out.data, out.runway, out.water);
  ui.terrainInput.value = heightsToText(heights, runway, water);
  if (applyEditorTerrain({ quiet: true })) showToast(`已载入预设 · ${button.textContent.trim()}`);
});

/* —— 环境设置：时间 / 季节 / 天气 —— */
function syncTimeUi() {
  if (ui.timeSlider) ui.timeSlider.value = String(env.time);
  if (ui.timeVal) ui.timeVal.textContent = formatTimeLabel(env.time);
}

if (ui.timeSlider) {
  ui.timeSlider.addEventListener('input', () => {
    env.time = parseFloat(ui.timeSlider.value);
    syncTimeUi();
    applyEnvironment();
  });
  ui.timeSlider.addEventListener('change', () => {
    showToast(`时间 · ${formatTimeLabel(env.time)}`);
  });
}

if (ui.timeChips) {
  ui.timeChips.addEventListener('click', (e) => {
    const btn = e.target.closest('button[data-time]');
    if (!btn) return;
    env.time = parseFloat(btn.dataset.time);
    syncTimeUi();
    applyEnvironment();
    showToast(`时间 · ${formatTimeLabel(env.time)}`);
  });
}

if (ui.seasonSeg) {
  ui.seasonSeg.addEventListener('click', (e) => {
    const btn = e.target.closest('button[data-season]');
    if (!btn) return;
    env.season = parseInt(btn.dataset.season, 10);
    ui.seasonSeg.querySelectorAll('button').forEach((b) => b.classList.toggle('active', b === btn));
    applyEnvironment();
    showToast(`季节 · ${SEASON_NAMES[env.season]}`);
  });
}

if (ui.weatherSeg) {
  ui.weatherSeg.addEventListener('click', (e) => {
    const btn = e.target.closest('button[data-weather]');
    if (!btn) return;
    env.weather = parseInt(btn.dataset.weather, 10);
    ui.weatherSeg.querySelectorAll('button').forEach((b) => b.classList.toggle('active', b === btn));
    applyEnvironment();
    showToast(`天气 · ${WEATHER_NAMES[env.weather]}`);
  });
}

ui.crashReset.addEventListener('click', () => resetFlight());
ui.crashEdit.addEventListener('click', () => {
  if (!started) beginFlight();
  resetFlight({ silent: true });
  openEditor();
  showToast('修改高度图后点击“应用地形”');
});

/* Touch UI (/mobile 触屏版 & 手机自动启用) */

let touchUi = null;

function buildTouchUi() {
  const root = document.getElementById('touchUi');
  if (!root) return;
  root.innerHTML = `
    <div class="t-pad" aria-label="触屏操纵盘">
      <div class="t-pad-ring"></div>
      <div class="t-pad-center"></div>
      <span class="t-pad-key up">W</span>
      <span class="t-pad-key down">S</span>
      <span class="t-pad-key left">A</span>
      <span class="t-pad-key right">D</span>
    </div>
    <div class="t-throttle">
      <div class="t-thr-label">油门</div>
      <div class="t-lever">
        <div class="t-lever-fill"><div class="t-lever-handle"></div></div>
      </div>
      <div class="t-thr-num">0%</div>
      <div class="t-thr-aux">
        <button class="t-btn aux" data-act="brake">刹车(B)</button>
        <button class="t-btn aux" data-act="rev">反推(X)</button>
      </div>
    </div>
    <div class="t-actions">
      <button class="t-btn redundant" data-act="t-up">拉起(S)</button>
      <button class="t-btn redundant" data-act="t-down">俯冲(W)</button>
      <button class="t-btn redundant" data-act="t-left">左滚(A)</button>
      <button class="t-btn redundant" data-act="t-right">右滚(D)</button>
      <button class="t-btn" data-act="t-yaw-l">左偏(Q)</button>
      <button class="t-btn gear" data-act="gear">起落架(G)</button>
      <button class="t-btn" data-act="t-yaw-r">右偏(E)</button>
      <button class="t-btn" data-act="cam">视角(C)</button>
      <button class="t-btn" data-act="pause">暂停(P)</button>
      <button class="t-btn" data-act="edit">模拟设置(T)</button>
      <button class="t-btn" data-act="reset">重置(R)</button>
    </div>
  `;

  touchUi = {
    fill: root.querySelector('.t-lever-fill'),
    num: root.querySelector('.t-thr-num'),
    gear: root.querySelector('.t-btn.gear'),
  };

  const lever = root.querySelector('.t-lever');
  let dragging = false;
  const setThrottle = (clientY) => {
    const rect = lever.getBoundingClientRect();
    const t = clamp(1 - (clientY - rect.top) / rect.height, 0, 1);
    state.throttle = t;
  };
  lever.addEventListener('pointerdown', (e) => {
    dragging = true;
    try { lever.setPointerCapture(e.pointerId); } catch (_) { /* no-op */ }
    setThrottle(e.clientY);
  });
  lever.addEventListener('pointermove', (e) => { if (dragging) setThrottle(e.clientY); });
  const endLever = () => { dragging = false; };
  lever.addEventListener('pointerup', endLever);
  lever.addEventListener('pointercancel', endLever);

  const pad = root.querySelector('.t-pad');
  let padActive = false, padId = null, sx = 0, sy = 0;
  pad.addEventListener('pointerdown', (e) => {
    padActive = true; padId = e.pointerId; sx = e.clientX; sy = e.clientY;
    try { pad.setPointerCapture(e.pointerId); } catch (_) { /* no-op */ }
  });
  pad.addEventListener('pointermove', (e) => {
    if (!padActive || e.pointerId !== padId) return;
    pointerInput.roll = clamp((e.clientX - sx) / (window.innerWidth * 0.12), -1, 1);
    pointerInput.pitch = clamp((e.clientY - sy) / (window.innerHeight * 0.12), -1, 1);
  });
  const endPad = () => { padActive = false; pointerInput.pitch = 0; pointerInput.roll = 0; };
  pad.addEventListener('pointerup', endPad);
  pad.addEventListener('pointercancel', endPad);

  const keyMap = {
    't-up': 'KeyS', 't-down': 'KeyW',
    't-left': 'KeyA', 't-right': 'KeyD',
    't-yaw-l': 'KeyQ', 't-yaw-r': 'KeyE',
  };
  root.querySelectorAll('[data-act]').forEach((btn) => {
    const act = btn.dataset.act;
    const down = (e) => {
      e.preventDefault();
      if (act === 'gear') toggleGear();
      else if (act === 'cam') cycleCamera();
      else if (act === 'pause') togglePause();
      else if (act === 'edit') toggleEditor();
      else if (act === 'reset') resetFlight();
      else if (act === 'brake') { state.touchBrake = true; btn.classList.add('on'); }
      else if (act === 'rev') { state.touchReverse = true; btn.classList.add('on'); }
      else if (keyMap[act]) keys.add(keyMap[act]);
    };
    const up = (e) => {
      e.preventDefault();
      if (act === 'brake') { state.touchBrake = false; btn.classList.remove('on'); return; }
      if (act === 'rev') { state.touchReverse = false; btn.classList.remove('on'); return; }
      if (keyMap[act]) keys.delete(keyMap[act]);
    };
    btn.addEventListener('pointerdown', down);
    btn.addEventListener('pointerup', up);
    btn.addEventListener('pointerleave', up);
    btn.addEventListener('pointercancel', up);
  });
}

if (document.body.classList.contains('touch-mode')) buildTouchUi();

/* Boot */

const bootPreset = presetOut(presetAirfield);
rebuildTerrain(bootPreset.data, bootPreset.runway, bootPreset.water);
ui.terrainInput.value = heightsToText(heights, runway, water);
setEditorMessage('支持逗号、空格分隔；R 表示跑道，W 表示水域（河流/湖泊），例如 (1,R,R,R,1) 或 (3,W,W,3)。修改后点击“应用地形”。');
buildCompass();
resetFlight({ silent: true });
updatePauseUI();
syncTimeUi();
applyEnvironment();

ui.terrainInput.addEventListener('keydown', (event) => {
  if (event.key === 'Escape') {
    event.preventDefault();
    closeEditor();
  }
});

function onResize() {
  const width = window.innerWidth;
  const height = window.innerHeight;
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.setSize(width, height);
  camera.aspect = width / height;
  camera.updateProjectionMatrix();
}

window.addEventListener('resize', onResize);
onResize();

function animate(now) {
  requestAnimationFrame(animate);
  const dt = Math.min(Math.max((now - lastFrame) / 1000, 0), 0.05);
  lastFrame = now;
  elapsed += dt;

  if (started && !paused && !state.crashed) updateFlight(dt);
  updateCamera(dt);
  updateHUD();

  waterTexture.offset.x += dt * 0.0022;
  waterTexture.offset.y += dt * 0.0011;

  updateWeather(dt);
  renderer.render(scene, camera);
}

requestAnimationFrame(animate);
