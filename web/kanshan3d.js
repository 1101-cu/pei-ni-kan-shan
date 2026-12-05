/* ============================================================================
 * 《陪你看山》3D 青绿山水小岛引擎 (Three.js r147, 100% 离线零外部 CDN 依赖)
 * 五大地标各占一处山景，操控立体 3D 刘看山漫步到达即可进入对应功能
 * ============================================================================ */
(function (global) {
  "use strict";

  const STATIONS = [
    {
      idx: 0,
      name: "围读",
      place: "青绿书阁",
      hint: "五座山发布前围读 · 改写与知乎讨论对照",
      x: -7.2, z: -4.4,
      entryX: -5.3, entryZ: -3.0,
      blockR: 2.05,
      color: 0x2e6460,
      hex: "#2E6460"
    },
    {
      idx: 1,
      name: "深夜圆桌",
      place: "月下圆亭",
      hint: "五座山角色卡倾诉 · 双人圆桌主持人退场",
      x: 0.3, z: -8.3,
      entryX: 0.2, entryZ: -5.9,
      blockR: 2.05,
      color: 0xd07c48,
      hex: "#C8733E"
    },
    {
      idx: 2,
      name: "Idea 开源社区",
      place: "灵感共创树",
      hint: "创意版 GitHub · Fork 派生、Issue 讨论与 PR 共创",
      x: 7.6, z: -3.5,
      entryX: 5.5, entryZ: -2.4,
      blockR: 1.95,
      color: 0x5c8a58,
      hex: "#4C7F4D"
    },
    {
      idx: 3,
      name: "桌宠与日记",
      place: "看山小屋",
      hint: "透明桌宠互动 · 5 角色切换与本机内心日记",
      x: -6.5, z: 5.3,
      entryX: -4.6, entryZ: 3.8,
      blockR: 2.05,
      color: 0xc85a48,
      hex: "#C85A48"
    },
    {
      idx: 4,
      name: "模型分配师",
      place: "星盘观星台",
      hint: "多模型分岗协同 · Token 与耗时降本可视化",
      x: 6.4, z: 5.4,
      entryX: 4.5, entryZ: 3.9,
      blockR: 1.95,
      color: 0x3b7688,
      hex: "#2F6B7E"
    }
  ];

  const KANSHAN_LINES = [
    "嗯，我在呢。想去哪一座山看看？",
    "点一下地面或建筑，我就慢慢走过去。",
    "青绿书阁里，五座山正等着围读你的草稿。",
    "月下圆亭亮着暖灯，今晚想跟谁聊一会儿？",
    "灵感共创树上挂着大家开源的点子，去看看吧。"
  ];

  function createKanshanWorld(opts) {
    const THREE = global.THREE;
    if (!THREE) return null;

    const container = opts.container;
    const labelsHost = opts.labelsHost;
    const onOpenStation = opts.onOpenStation || function () {};
    const onNearChange = opts.onNearChange || function () {};
    const onModeChange = opts.onModeChange || function () {};

    // WebGL check
    let renderer;
    try {
      renderer = new THREE.WebGLRenderer({ antialias: true, alpha: false, powerPreference: "high-performance" });
    } catch (e) {
      return null;
    }

    const isMobileInit = window.innerWidth <= 820;
    const initAspect = (container.clientWidth || window.innerWidth) / (container.clientHeight || window.innerHeight);
    const isPortraitInit = initAspect < 0.8;
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.setSize(container.clientWidth || window.innerWidth, container.clientHeight || window.innerHeight);
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    renderer.outputEncoding = THREE.sRGBEncoding;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 0.98;
    container.innerHTML = "";
    container.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    const dayFogColor = new THREE.Color(0xdcebe4);
    const nightFogColor = new THREE.Color(0x0b1b19);
    scene.background = dayFogColor.clone();
    scene.fog = new THREE.FogExp2(dayFogColor.getHex(), 0.0085);

    const camera = new THREE.PerspectiveCamera(
      isPortraitInit ? 52 : (isMobileInit ? 46 : 40),
      initAspect,
      0.5,
      180
    );

    // ===== Lighting =====
    const hemiLight = new THREE.HemisphereLight(0xf0f8f4, 0x3b6354, 0.62);
    scene.add(hemiLight);

    const sunLight = new THREE.DirectionalLight(0xfff1d6, 0.96);
    sunLight.position.set(16, 26, 14);
    sunLight.castShadow = true;
    const smSize = isMobileInit ? 1024 : 2048;
    sunLight.shadow.mapSize.set(smSize, smSize);
    sunLight.shadow.camera.near = 2;
    sunLight.shadow.camera.far = 70;
    const sc = 19;
    sunLight.shadow.camera.left = -sc;
    sunLight.shadow.camera.right = sc;
    sunLight.shadow.camera.top = sc;
    sunLight.shadow.camera.bottom = -sc;
    sunLight.shadow.bias = -0.0005;
    scene.add(sunLight);

    const fillLight = new THREE.DirectionalLight(0x9acbc1, 0.24);
    fillLight.position.set(-14, 10, -12);
    scene.add(fillLight);

    // ===== Sky Dome with Soft Vertical Gradient =====
    const skyUniforms = {
      topColor: { value: new THREE.Color(0x8bbdb5) },
      bottomColor: { value: new THREE.Color(0xecf2e8) },
      offset: { value: 6 },
      exponent: { value: 0.65 }
    };
    const skyMat = new THREE.ShaderMaterial({
      uniforms: skyUniforms,
      vertexShader: [
        "varying vec3 vWorldPos;",
        "void main(){",
        "  vec4 wp = modelMatrix * vec4(position, 1.0);",
        "  vWorldPos = wp.xyz;",
        "  gl_Position = projectionMatrix * viewMatrix * wp;",
        "}"
      ].join("\n"),
      fragmentShader: [
        "uniform vec3 topColor;",
        "uniform vec3 bottomColor;",
        "uniform float offset;",
        "uniform float exponent;",
        "varying vec3 vWorldPos;",
        "void main(){",
        "  float h = normalize(vWorldPos + vec3(0.0, offset, 0.0)).y;",
        "  gl_FragColor = vec4(mix(bottomColor, topColor, max(pow(max(h, 0.0), exponent), 0.0)), 1.0);",
        "}"
      ].join("\n"),
      side: THREE.BackSide,
      depthWrite: false
    });
    scene.add(new THREE.Mesh(new THREE.SphereGeometry(95, 24, 16), skyMat));

    // Stars (visible at night)
    const starPositions = [];
    for (let i = 0; i < 220; i++) {
      const th = Math.random() * Math.PI * 2;
      const ph = Math.random() * Math.PI * 0.42 + 0.08;
      const r = 76;
      starPositions.push(r * Math.cos(ph) * Math.cos(th), r * Math.sin(ph) + 6, r * Math.cos(ph) * Math.sin(th));
    }
    const starGeo = new THREE.BufferGeometry();
    starGeo.setAttribute("position", new THREE.Float32BufferAttribute(starPositions, 3));
    const starMat = new THREE.PointsMaterial({ color: 0xfff6dc, size: 0.55, transparent: true, opacity: 0, fog: false });
    const stars = new THREE.Points(starGeo, starMat);
    scene.add(stars);

    // ===== Mirror Lake =====
    const lakeMat = new THREE.MeshStandardMaterial({
      color: 0x4d8e87,
      roughness: 0.24,
      metalness: 0.16
    });
    const lake = new THREE.Mesh(new THREE.CircleGeometry(92, 48), lakeMat);
    lake.rotation.x = -Math.PI / 2;
    lake.position.y = -0.58;
    lake.receiveShadow = true;
    scene.add(lake);

    // Subtle animated water ripples around the island
    const rippleRings = [];
    for (let i = 0; i < 3; i++) {
      const rm = new THREE.Mesh(
        new THREE.RingGeometry(14.8 + i * 1.4, 15.05 + i * 1.4, 64),
        new THREE.MeshBasicMaterial({ color: 0xe6f6f2, transparent: true, opacity: 0.28 - i * 0.06, side: THREE.DoubleSide })
      );
      rm.rotation.x = -Math.PI / 2;
      rm.position.y = -0.53;
      scene.add(rm);
      rippleRings.push(rm);
    }

    // ===== Sculpted Main Island =====
    const islandGroup = new THREE.Group();
    scene.add(islandGroup);

    // Rocky rim under island
    const cliffGeo = new THREE.CylinderGeometry(14.5, 12.6, 1.35, 42);
    const cliffMat = new THREE.MeshStandardMaterial({ color: 0x677e76, roughness: 0.92, flatShading: true });
    const cliff = new THREE.Mesh(cliffGeo, cliffMat);
    cliff.position.y = -0.68;
    cliff.receiveShadow = true;
    islandGroup.add(cliff);

    // Walkable lush meadow top (Song-dynasty mineral celadon-jade grass)
    const meadowGeo = new THREE.CylinderGeometry(14.3, 14.55, 0.26, 48);
    const meadowMat = new THREE.MeshStandardMaterial({ color: 0x7ba991, roughness: 0.92, metalness: 0.02 });
    const groundMesh = new THREE.Mesh(meadowGeo, meadowMat);
    groundMesh.position.y = -0.13;
    groundMesh.receiveShadow = true;
    islandGroup.add(groundMesh);

    // Soft rolling meadow accent mounds around outer edges
    const moundSpecs = [
      [-11.4, -0.5, 2.9, 0.55, 0x67977f],
      [11.3, 1.8, 2.7, 0.52, 0x67977f],
      [-2.5, -11.8, 3.2, 0.62, 0x5d8d76],
      [2.2, 11.4, 3.0, 0.5, 0x6e9d86],
      [-10.2, 8.8, 2.5, 0.48, 0x5f8f78],
      [10.2, -8.5, 2.6, 0.5, 0x63937b]
    ];
    moundSpecs.forEach(m => {
      const mesh = new THREE.Mesh(
        new THREE.SphereGeometry(m[2], 18, 12),
        new THREE.MeshStandardMaterial({ color: m[4], roughness: 0.94 })
      );
      mesh.scale.set(1, m[3] / m[2], 1);
      mesh.position.set(m[0], -0.06, m[1]);
      mesh.receiveShadow = true;
      islandGroup.add(mesh);
    });

    // Central Stone Courtyard (看山石坪)
    const plazaMat = new THREE.MeshStandardMaterial({ color: 0xebe4d4, roughness: 0.88 });
    const plaza = new THREE.Mesh(new THREE.CylinderGeometry(3.0, 3.15, 0.1, 40), plazaMat);
    plaza.position.y = 0.02;
    plaza.receiveShadow = true;
    islandGroup.add(plaza);

    const plazaRing = new THREE.Mesh(
      new THREE.RingGeometry(2.35, 2.52, 48),
      new THREE.MeshBasicMaterial({ color: 0x2e6460, transparent: true, opacity: 0.36, side: THREE.DoubleSide })
    );
    plazaRing.rotation.x = -Math.PI / 2;
    plazaRing.position.y = 0.08;
    islandGroup.add(plazaRing);

    const innerDot = new THREE.Mesh(
      new THREE.CircleGeometry(0.45, 24),
      new THREE.MeshBasicMaterial({ color: 0xc85a48, transparent: true, opacity: 0.28 })
    );
    innerDot.rotation.x = -Math.PI / 2;
    innerDot.position.y = 0.08;
    islandGroup.add(innerDot);

    // Stepping stone paths radiating to the 5 stations
    const stoneMat = new THREE.MeshStandardMaterial({ color: 0xe6decb, roughness: 0.9 });
    STATIONS.forEach(st => {
      const steps = 6;
      for (let i = 1; i <= steps; i++) {
        const t = i / (steps + 1);
        const sx = st.entryX * t + (Math.sin(t * Math.PI) * (st.idx % 2 === 0 ? 0.35 : -0.35));
        const sz = st.entryZ * t;
        const r = 0.34 + (i % 2) * 0.07;
        const stone = new THREE.Mesh(new THREE.CylinderGeometry(r, r * 1.06, 0.07, 12), stoneMat);
        stone.position.set(sx, 0.02, sz);
        stone.rotation.y = i * 0.7;
        stone.receiveShadow = true;
        islandGroup.add(stone);
      }
    });

    // ===== Distant Layered Song-Dynasty Mountains (青绿叠嶂) =====
    const mountainColors = [0x6e9890, 0x55817a, 0x416c66, 0x7ca49c];
    const mtnSpecs = [
      [-28, -22, 11, 14], [-10, -32, 13, 17], [14, -30, 12, 16], [30, -18, 10, 13],
      [33, 6, 11, 12], [22, 27, 10, 11], [-2, 33, 12, 11], [-26, 24, 11, 12], [-34, 2, 10, 13]
    ];
    mtnSpecs.forEach((m, i) => {
      const peak = new THREE.Mesh(
        new THREE.ConeGeometry(m[2], m[3], 7),
        new THREE.MeshStandardMaterial({
          color: mountainColors[i % mountainColors.length],
          roughness: 0.92,
          flatShading: true
        })
      );
      peak.position.set(m[0], m[3] * 0.42 - 1.5, m[1]);
      peak.rotation.y = i * 1.1;
      scene.add(peak);
    });

    // ===== Stylized Pine Trees & Rocks =====
    const trees = [];
    const trunkMat = new THREE.MeshStandardMaterial({ color: 0x624635, roughness: 0.95 });
    const leafMats = [
      new THREE.MeshStandardMaterial({ color: 0x285b52, roughness: 0.85, flatShading: true }),
      new THREE.MeshStandardMaterial({ color: 0x356e61, roughness: 0.85, flatShading: true }),
      new THREE.MeshStandardMaterial({ color: 0x498470, roughness: 0.85, flatShading: true })
    ];
    function addPine(x, z, scVal) {
      const g = new THREE.Group();
      const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.18, 0.9, 7), trunkMat);
      trunk.position.y = 0.45;
      trunk.castShadow = true;
      g.add(trunk);
      for (let k = 0; k < 3; k++) {
        const cone = new THREE.Mesh(new THREE.ConeGeometry(0.82 - k * 0.18, 1.1 - k * 0.14, 7), leafMats[k]);
        cone.position.y = 1.05 + k * 0.58;
        cone.rotation.y = k * 0.9;
        cone.castShadow = true;
        cone.receiveShadow = true;
        g.add(cone);
      }
      g.position.set(x, 0, z);
      g.scale.setScalar(scVal);
      g.userData.phase = Math.random() * Math.PI * 2;
      scene.add(g);
      trees.push(g);
    }
    const treeCoords = [
      [-11.5, -5.2, 1.15], [-10.6, -7.8, 0.9], [-4.8, -10.8, 1.2], [4.6, -10.6, 1.1],
      [10.8, -7.4, 1.0], [11.9, -0.5, 1.25], [11.2, 3.8, 0.95], [10.0, 8.2, 1.1],
      [1.8, 11.2, 1.05], [-2.5, 11.4, 0.9], [-9.8, 8.9, 1.18], [-11.8, 2.2, 1.08],
      [-11.6, -1.2, 0.85], [4.2, -11.6, 0.82], [-8.8, -9.2, 0.88], [9.4, 1.1, 0.82]
    ];
    treeCoords.forEach(c => addPine(c[0], c[1], c[2]));

    // Mossy decorative boulders
    const rockMat = new THREE.MeshStandardMaterial({ color: 0x9aa9a3, roughness: 0.92, flatShading: true });
    [[-10.2, 0.4, 0.65], [10.4, -0.8, 0.55], [-3.2, -10.2, 0.58], [3.6, 10.2, 0.6], [-8.6, 9.6, 0.5]].forEach(r => {
      const m = new THREE.Mesh(new THREE.DodecahedronGeometry(r[2], 0), rockMat);
      m.scale.set(1.2, 0.72, 1.0);
      m.position.set(r[0], r[2] * 0.28, r[1]);
      m.castShadow = true;
      m.receiveShadow = true;
      scene.add(m);
    });

    // Drifting low-poly clouds
    const clouds = [];
    const cloudMat = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 0.95, transparent: true, opacity: 0.85 });
    [[-18, 13, -18, 1.2], [14, 15, -22, 1.4], [22, 12, 8, 1.0], [-20, 14, 10, 1.1]].forEach(c => {
      const cg = new THREE.Group();
      [[0, 0, 0, 1.6], [1.4, -0.2, 0.3, 1.15], [-1.3, -0.15, -0.2, 1.2]].forEach(p => {
        const s = new THREE.Mesh(new THREE.SphereGeometry(p[3], 10, 8), cloudMat);
        s.scale.set(1.3, 0.58, 0.9);
        s.position.set(p[0], p[1], p[2]);
        cg.add(s);
      });
      cg.position.set(c[0], c[1], c[2]);
      cg.scale.setScalar(c[3]);
      cg.userData.baseX = c[0];
      cg.userData.speed = 0.25 + Math.random() * 0.18;
      scene.add(cg);
      clouds.push(cg);
    });

    // Floating Fireflies / Ink-Gold Motes
    const moteCount = 46;
    const motePos = new Float32Array(moteCount * 3);
    const moteSeed = [];
    for (let i = 0; i < moteCount; i++) {
      const ang = Math.random() * Math.PI * 2;
      const rad = 2.0 + Math.random() * 11.5;
      motePos[i * 3] = Math.cos(ang) * rad;
      motePos[i * 3 + 1] = 0.8 + Math.random() * 4.2;
      motePos[i * 3 + 2] = Math.sin(ang) * rad;
      moteSeed.push({ ang, rad, y0: motePos[i * 3 + 1], sp: 0.4 + Math.random() * 0.7 });
    }
    const moteGeo = new THREE.BufferGeometry();
    moteGeo.setAttribute("position", new THREE.BufferAttribute(motePos, 3));
    const moteMat = new THREE.PointsMaterial({ color: 0xffe49c, size: 0.22, transparent: true, opacity: 0.55 });
    const motes = new THREE.Points(moteGeo, moteMat);
    scene.add(motes);

    // ===== Night-reactive emissive lamps & point lights =====
    const lanternGlowMats = [];
    const nightPointLights = [];
    function makeLanternMat(hex) {
      const m = new THREE.MeshStandardMaterial({
        color: hex,
        emissive: new THREE.Color(hex),
        emissiveIntensity: 0.55,
        roughness: 0.35
      });
      lanternGlowMats.push(m);
      return m;
    }
    function addStationLight(parent, x, y, z, hex) {
      const pl = new THREE.PointLight(hex, 0.25, 13, 1.5);
      pl.position.set(x, y, z);
      parent.add(pl);
      nightPointLights.push(pl);
      return pl;
    }

    // ===== Build 5 Distinct Architectural Landmarks =====
    const clickableMeshes = [];
    const stationObjects = [];
    const animRefs = { astrolabeRings: [], astrolabeOrbs: [], ideaOrbs: [], smokePuffs: [], lanterns: [] };

    function registerClickable(obj, stationIdx) {
      obj.traverse(ch => {
        if (ch.isMesh) {
          ch.userData.stationIdx = stationIdx;
          clickableMeshes.push(ch);
        }
      });
    }

    STATIONS.forEach(st => {
      const root = new THREE.Group();
      root.position.set(st.x, 0, st.z);
      // Face gently toward the center plaza (cottage angles slightly toward camera so door & warm window shine!)
      root.rotation.y = st.idx === 3 ? 0.62 : Math.atan2(-st.x, -st.z);
      scene.add(root);

      // Stone base dais
      const base = new THREE.Mesh(
        new THREE.CylinderGeometry(2.1, 2.3, 0.26, 24),
        new THREE.MeshStandardMaterial({ color: 0xeae3d2, roughness: 0.88 })
      );
      base.position.y = 0.13;
      base.receiveShadow = true;
      base.castShadow = true;
      root.add(base);

      if (st.idx === 0) {
        // 0 · 围读 · 青绿书阁 (Jade Editorial Pavilion)
        const pillarMat = new THREE.MeshStandardMaterial({ color: 0xb85343, roughness: 0.72 });
        const roofMat = new THREE.MeshStandardMaterial({ color: 0x2c615d, roughness: 0.55, flatShading: true });
        [[-1.25, -1.25], [1.25, -1.25], [-1.25, 1.25], [1.25, 1.25]].forEach(p => {
          const pil = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.12, 2.35, 10), pillarMat);
          pil.position.set(p[0], 1.4, p[1]);
          pil.castShadow = true;
          root.add(pil);
        });
        const roof1 = new THREE.Mesh(new THREE.ConeGeometry(2.55, 1.05, 8), roofMat);
        roof1.position.y = 3.0;
        roof1.rotation.y = Math.PI / 8;
        roof1.castShadow = true;
        root.add(roof1);
        const roof2 = new THREE.Mesh(new THREE.ConeGeometry(1.55, 0.82, 8), roofMat);
        roof2.position.y = 3.72;
        roof2.rotation.y = Math.PI / 8;
        roof2.castShadow = true;
        root.add(roof2);
        const finial = new THREE.Mesh(new THREE.SphereGeometry(0.18, 12, 10), new THREE.MeshStandardMaterial({ color: 0xdab464, metalness: 0.45, roughness: 0.3 }));
        finial.position.y = 4.18;
        root.add(finial);
        // Desk + books + warm scroll lantern
        const desk = new THREE.Mesh(new THREE.BoxGeometry(1.3, 0.58, 0.72), new THREE.MeshStandardMaterial({ color: 0x7a5c47, roughness: 0.85 }));
        desk.position.set(0, 0.55, 0);
        desk.castShadow = true;
        root.add(desk);
        const scroll = new THREE.Mesh(new THREE.BoxGeometry(0.76, 0.04, 0.42), new THREE.MeshStandardMaterial({ color: 0xfbf7ea, roughness: 0.75 }));
        scroll.position.set(-0.08, 0.87, 0);
        root.add(scroll);
        const book1 = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.12, 0.34), new THREE.MeshStandardMaterial({ color: 0x2e6460, roughness: 0.7 }));
        book1.position.set(0.42, 0.9, 0.06);
        book1.rotation.y = 0.25;
        root.add(book1);
        const lamp = new THREE.Mesh(new THREE.CylinderGeometry(0.16, 0.16, 0.38, 12), makeLanternMat(0xffd78c));
        lamp.position.set(0, 2.22, 0);
        root.add(lamp);
        animRefs.lanterns.push(lamp);
        addStationLight(root, 0, 2.1, 0, 0xffd280);
      } else if (st.idx === 1) {
        // 1 · 深夜圆桌 · 月下圆亭 (Moonlit Tea Table)
        const woodMat = new THREE.MeshStandardMaterial({ color: 0x7b5b45, roughness: 0.84 });
        // Graceful moon gate arch behind table
        const arch = new THREE.Mesh(new THREE.TorusGeometry(1.85, 0.14, 10, 32, Math.PI), woodMat);
        arch.position.set(0, 1.2, -1.05);
        arch.castShadow = true;
        root.add(arch);
        [-1.85, 1.85].forEach(ax => {
          const post = new THREE.Mesh(new THREE.CylinderGeometry(0.13, 0.15, 1.15, 10), woodMat);
          post.position.set(ax, 0.75, -1.05);
          post.castShadow = true;
          root.add(post);
        });
        // Glowing crescent moon crest
        const moon = new THREE.Mesh(new THREE.SphereGeometry(0.38, 16, 14), makeLanternMat(0xffe6a6));
        moon.scale.set(1, 1, 0.45);
        moon.position.set(0, 3.05, -1.05);
        root.add(moon);
        // Round tea table + teapot + cushions
        const tableTop = new THREE.Mesh(new THREE.CylinderGeometry(0.92, 0.92, 0.1, 24), woodMat);
        tableTop.position.set(0, 0.78, 0.15);
        tableTop.castShadow = true;
        root.add(tableTop);
        const tableLeg = new THREE.Mesh(new THREE.CylinderGeometry(0.22, 0.34, 0.56, 12), woodMat);
        tableLeg.position.set(0, 0.48, 0.15);
        root.add(tableLeg);
        const teapot = new THREE.Mesh(new THREE.SphereGeometry(0.18, 12, 10), new THREE.MeshStandardMaterial({ color: 0xc85a48, roughness: 0.45 }));
        teapot.scale.set(1.1, 0.85, 1.1);
        teapot.position.set(0, 0.96, 0.15);
        root.add(teapot);
        const cushColors = [0x3c716b, 0xc8733e, 0x6f8b67, 0x3c716b];
        for (let k = 0; k < 4; k++) {
          const ang = (k / 4) * Math.PI * 2 + Math.PI / 4;
          const cush = new THREE.Mesh(new THREE.CylinderGeometry(0.32, 0.35, 0.16, 14), new THREE.MeshStandardMaterial({ color: cushColors[k], roughness: 0.9 }));
          cush.position.set(Math.cos(ang) * 1.38, 0.34, 0.15 + Math.sin(ang) * 1.38);
          cush.castShadow = true;
          root.add(cush);
        }
        // Two warm hanging lanterns
        [-1.35, 1.35].forEach(lx => {
          const lmp = new THREE.Mesh(new THREE.SphereGeometry(0.22, 12, 10), makeLanternMat(0xffbe6b));
          lmp.scale.set(0.92, 1.2, 0.92);
          lmp.position.set(lx, 2.35, -0.75);
          root.add(lmp);
          animRefs.lanterns.push(lmp);
        });
        addStationLight(root, 0, 2.0, 0, 0xffbd6b);
      } else if (st.idx === 2) {
        // 2 · Idea 开源社区 · 灵感共创树 (Open Idea Tree)
        const barkMat = new THREE.MeshStandardMaterial({ color: 0x6f523e, roughness: 0.95 });
        const mainTrunk = new THREE.Mesh(new THREE.CylinderGeometry(0.26, 0.44, 2.2, 10), barkMat);
        mainTrunk.position.y = 1.25;
        mainTrunk.castShadow = true;
        root.add(mainTrunk);
        // Three forked branches (Fork metaphor!)
        [[0.55, 2.25, 0.15, -0.45], [-0.52, 2.15, -0.2, 0.48], [0.05, 2.35, 0.5, 0.35]].forEach(b => {
          const br = new THREE.Mesh(new THREE.CylinderGeometry(0.1, 0.18, 1.35, 8), barkMat);
          br.position.set(b[0], b[1], b[2]);
          br.rotation.z = b[3];
          br.castShadow = true;
          root.add(br);
        });
        // Stylized lush canopy puffs
        const canMat1 = new THREE.MeshStandardMaterial({ color: 0x457f6c, roughness: 0.85, flatShading: true });
        const canMat2 = new THREE.MeshStandardMaterial({ color: 0x629b7e, roughness: 0.85, flatShading: true });
        [[0, 3.25, 0, 1.25, canMat1], [-1.05, 2.75, -0.25, 0.88, canMat2], [1.02, 2.85, 0.2, 0.92, canMat2], [0.1, 2.9, 0.88, 0.82, canMat1]].forEach(c => {
          const cf = new THREE.Mesh(new THREE.IcosahedronGeometry(c[3], 1), c[4]);
          cf.scale.set(1.12, 0.78, 1.08);
          cf.position.set(c[0], c[1], c[2]);
          cf.castShadow = true;
          root.add(cf);
        });
        // Glowing floating Idea Lantern Orbs (Stars & Forks)
        const orbHexes = [0xffcf6e, 0xff8c66, 0x8be2ce, 0xffe49e, 0x9de69c, 0xffb36b];
        for (let k = 0; k < 6; k++) {
          const ang = (k / 6) * Math.PI * 2;
          const orb = new THREE.Mesh(new THREE.OctahedronGeometry(0.22, 0), makeLanternMat(orbHexes[k]));
          orb.position.set(Math.cos(ang) * 1.48, 2.35 + (k % 2) * 0.45, Math.sin(ang) * 1.48);
          orb.userData.baseY = orb.position.y;
          orb.userData.phase = k * 1.1;
          root.add(orb);
          animRefs.ideaOrbs.push(orb);
        }
        // Wooden open-source notice board
        const board = new THREE.Mesh(new THREE.BoxGeometry(1.1, 0.8, 0.08), new THREE.MeshStandardMaterial({ color: 0xf7f4e8, roughness: 0.8 }));
        board.position.set(1.25, 0.95, 0.95);
        board.rotation.y = -0.5;
        board.castShadow = true;
        root.add(board);
        addStationLight(root, 0, 2.6, 0, 0x9ef0d2);
      } else if (st.idx === 3) {
        // 3 · 桌宠与日记 · 看山小屋 (Kanshan's Cozy Cabin)
        const wallMat = new THREE.MeshStandardMaterial({ color: 0xf6f1e4, roughness: 0.88 });
        const roofMat = new THREE.MeshStandardMaterial({ color: 0x3b6e65, roughness: 0.72, flatShading: true });
        const house = new THREE.Mesh(new THREE.BoxGeometry(2.15, 1.55, 1.85), wallMat);
        house.position.set(0, 1.02, -0.15);
        house.castShadow = true;
        house.receiveShadow = true;
        root.add(house);
        const roof = new THREE.Mesh(new THREE.ConeGeometry(2.05, 1.45, 4), roofMat);
        roof.position.set(0, 2.48, -0.15);
        roof.rotation.y = Math.PI / 4;
        roof.castShadow = true;
        root.add(roof);
        // Chimney + animated smoke puffs
        const chim = new THREE.Mesh(new THREE.BoxGeometry(0.36, 0.9, 0.36), new THREE.MeshStandardMaterial({ color: 0xb66552, roughness: 0.88 }));
        chim.position.set(0.68, 2.65, -0.45);
        chim.castShadow = true;
        root.add(chim);
        const smokeMat = new THREE.MeshStandardMaterial({ color: 0xffffff, transparent: true, opacity: 0.55, roughness: 1 });
        for (let k = 0; k < 3; k++) {
          const puff = new THREE.Mesh(new THREE.SphereGeometry(0.18 + k * 0.05, 10, 8), smokeMat.clone());
          puff.position.set(0.68, 3.25 + k * 0.45, -0.45);
          puff.userData.phase = k / 3;
          root.add(puff);
          animRefs.smokePuffs.push(puff);
        }
        // Cozy door + warm glowing front & side windows
        const door = new THREE.Mesh(new THREE.BoxGeometry(0.56, 0.96, 0.08), new THREE.MeshStandardMaterial({ color: 0x7c5740, roughness: 0.82 }));
        door.position.set(-0.36, 0.74, 0.79);
        root.add(door);
        const win = new THREE.Mesh(new THREE.CircleGeometry(0.32, 16), makeLanternMat(0xffcf66));
        win.position.set(0.48, 1.08, 0.79);
        root.add(win);
        const winSide = new THREE.Mesh(new THREE.CircleGeometry(0.28, 16), makeLanternMat(0xffcf66));
        winSide.rotation.y = Math.PI / 2;
        winSide.position.set(1.09, 1.06, -0.1);
        root.add(winSide);
        // Cute diary mailbox beside cottage
        const mbPost = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 0.85, 8), new THREE.MeshStandardMaterial({ color: 0x6d5240 }));
        mbPost.position.set(1.42, 0.65, 0.72);
        root.add(mbPost);
        const mbBox = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.3, 0.32), new THREE.MeshStandardMaterial({ color: 0xc85a48, roughness: 0.6 }));
        mbBox.position.set(1.42, 1.12, 0.72);
        mbBox.castShadow = true;
        root.add(mbBox);
        addStationLight(root, 0.45, 1.2, 1.1, 0xffcf73);
      } else if (st.idx === 4) {
        // 4 · 模型分配师 · 星盘观星台 (Armillary Astrolabe Observatory)
        const step2 = new THREE.Mesh(
          new THREE.CylinderGeometry(1.45, 1.65, 0.34, 24),
          new THREE.MeshStandardMaterial({ color: 0xd9e6e1, roughness: 0.75 })
        );
        step2.position.y = 0.42;
        step2.castShadow = true;
        step2.receiveShadow = true;
        root.add(step2);
        const ped = new THREE.Mesh(
          new THREE.CylinderGeometry(0.42, 0.64, 0.95, 16),
          new THREE.MeshStandardMaterial({ color: 0x2e6460, roughness: 0.55 })
        );
        ped.position.y = 1.02;
        ped.castShadow = true;
        root.add(ped);
        // Luminous core + 3 rotating brass/jade astrolabe rings
        const core = new THREE.Mesh(new THREE.OctahedronGeometry(0.34, 1), makeLanternMat(0x7be0d3));
        core.position.y = 2.48;
        root.add(core);
        const ringConfigs = [
          { r: 1.25, col: 0xd7b368, rx: 0.45, ry: 0.2, sp: 0.45 },
          { r: 0.96, col: 0x3b8a82, rx: -0.65, ry: 0.8, sp: -0.68 },
          { r: 0.68, col: 0xd46a55, rx: 1.1, ry: 0.1, sp: 0.92 }
        ];
        const orbColors = [0x6be0c8, 0xff8b6b, 0xffd76e];
        ringConfigs.forEach((rc, k) => {
          const rg = new THREE.Group();
          rg.position.y = 2.48;
          rg.rotation.set(rc.rx, rc.ry, 0);
          const tor = new THREE.Mesh(
            new THREE.TorusGeometry(rc.r, 0.045, 10, 40),
            new THREE.MeshStandardMaterial({ color: rc.col, metalness: 0.45, roughness: 0.35 })
          );
          rg.add(tor);
          const orb = new THREE.Mesh(new THREE.SphereGeometry(0.16, 14, 12), makeLanternMat(orbColors[k]));
          orb.position.set(rc.r, 0, 0);
          rg.add(orb);
          rg.userData.sp = rc.sp;
          root.add(rg);
          animRefs.astrolabeRings.push(rg);
        });
        addStationLight(root, 0, 2.5, 0, 0x8be2df);
      }

      registerClickable(root, st.idx);

      // Interactive Entrance Portal Ring in front of landmark
      const portalGroup = new THREE.Group();
      portalGroup.position.set(st.entryX, 0.05, st.entryZ);
      const ringOuter = new THREE.Mesh(
        new THREE.RingGeometry(0.86, 1.04, 36),
        new THREE.MeshBasicMaterial({ color: st.color, transparent: true, opacity: 0.55, side: THREE.DoubleSide })
      );
      ringOuter.rotation.x = -Math.PI / 2;
      portalGroup.add(ringOuter);

      const ringFill = new THREE.Mesh(
        new THREE.CircleGeometry(0.86, 32),
        new THREE.MeshBasicMaterial({ color: st.color, transparent: true, opacity: 0.12, side: THREE.DoubleSide })
      );
      ringFill.rotation.x = -Math.PI / 2;
      portalGroup.add(ringFill);

      // Subtle rising light halo cylinder
      const auraMat = new THREE.MeshBasicMaterial({ color: st.color, transparent: true, opacity: 0.09, side: THREE.DoubleSide, depthWrite: false });
      const aura = new THREE.Mesh(new THREE.CylinderGeometry(0.95, 0.95, 0.9, 28, 1, true), auraMat);
      aura.position.y = 0.45;
      portalGroup.add(aura);

      portalGroup.traverse(ch => { if (ch.isMesh) { ch.userData.stationIdx = st.idx; clickableMeshes.push(ch); } });
      scene.add(portalGroup);

      // Projected HTML Floating Label
      const lbl = document.createElement("button");
      lbl.type = "button";
      lbl.className = "k3d-label";
      lbl.innerHTML = `<span class="k3d-dot" style="background:${st.hex}"></span><span class="k3d-name">${st.name}</span><span class="k3d-place">${st.place}</span>`;
      lbl.addEventListener("click", ev => {
        ev.stopPropagation();
        walkToStation(st.idx, true);
      });
      labelsHost.appendChild(lbl);

      stationObjects.push({
        st,
        root,
        portalGroup,
        ringOuter,
        ringFill,
        aura,
        lbl,
        labelAnchor: new THREE.Vector3(st.x, st.idx === 0 ? 4.8 : st.idx === 2 ? 4.4 : 4.0, st.z)
      });
    });

    // ===== Target Ground Click Marker =====
    const targetRing = new THREE.Mesh(
      new THREE.RingGeometry(0.28, 0.44, 28),
      new THREE.MeshBasicMaterial({ color: 0x2e6460, transparent: true, opacity: 0, side: THREE.DoubleSide })
    );
    targetRing.rotation.x = -Math.PI / 2;
    targetRing.position.y = 0.07;
    scene.add(targetRing);

    // ===== Sculpted 3D Liu Kanshan (立体 Q 弹刘看山) =====
    const kanshan = new THREE.Group();
    const kanshanBodyGroup = new THREE.Group();
    kanshan.add(kanshanBodyGroup);

    const furMat = new THREE.MeshStandardMaterial({ color: 0xfcfcf9, roughness: 0.56, metalness: 0.02 });
    const blackMat = new THREE.MeshStandardMaterial({ color: 0x1d2022, roughness: 0.28, metalness: 0.06 });
    const limbMat = new THREE.MeshStandardMaterial({ color: 0x24282a, roughness: 0.55 });

    // Iconic smooth pear-shaped Arctic fox body via LatheGeometry
    const lathePts = [
      new THREE.Vector2(0.0, 0.0),
      new THREE.Vector2(0.36, 0.03),
      new THREE.Vector2(0.50, 0.20),
      new THREE.Vector2(0.53, 0.48),
      new THREE.Vector2(0.49, 0.85),
      new THREE.Vector2(0.44, 1.18),
      new THREE.Vector2(0.36, 1.38),
      new THREE.Vector2(0.20, 1.47),
      new THREE.Vector2(0.0, 1.49)
    ];
    const bodyMesh = new THREE.Mesh(new THREE.LatheGeometry(lathePts, 28), furMat);
    bodyMesh.position.y = 0.38;
    bodyMesh.scale.set(0.95, 1.0, 1.06);
    bodyMesh.castShadow = true;
    bodyMesh.receiveShadow = true;
    kanshanBodyGroup.add(bodyMesh);

    // Two sculpted upright rounded fox ears
    function makeEar(side) {
      const ear = new THREE.Mesh(new THREE.ConeGeometry(0.19, 0.52, 16), furMat);
      ear.scale.set(0.95, 1.0, 0.72);
      ear.position.set(side * 0.24, 1.93, -0.05);
      ear.rotation.z = -side * 0.14;
      ear.castShadow = true;
      return ear;
    }
    const earL = makeEar(-1), earR = makeEar(1);
    kanshanBodyGroup.add(earL, earR);

    // Iconic elongated white muzzle bridge + glossy oversized black nose (Facing +Z)
    const muzzle = new THREE.Mesh(new THREE.SphereGeometry(0.27, 18, 14), furMat);
    muzzle.scale.set(0.92, 0.78, 1.45);
    muzzle.position.set(0, 1.40, 0.42);
    muzzle.castShadow = true;
    kanshanBodyGroup.add(muzzle);

    const nose = new THREE.Mesh(new THREE.SphereGeometry(0.21, 20, 16), blackMat);
    nose.scale.set(0.96, 0.88, 1.15);
    nose.position.set(0, 1.44, 0.74);
    nose.castShadow = true;
    kanshanBodyGroup.add(nose);

    // Cute glossy black dot eyes
    [-0.22, 0.22].forEach(ex => {
      const eye = new THREE.Mesh(new THREE.SphereGeometry(0.062, 12, 10), blackMat);
      eye.position.set(ex, 1.52, 0.42);
      kanshanBodyGroup.add(eye);
    });

    // Chubby fluffy round tail at back (-Z)
    const tail = new THREE.Mesh(new THREE.SphereGeometry(0.24, 16, 12), furMat);
    tail.position.set(0, 0.68, -0.58);
    tail.castShadow = true;
    kanshanBodyGroup.add(tail);

    // Articulated slender black arms (pivoted at shoulder)
    function makeArm(side) {
      const pivot = new THREE.Group();
      pivot.position.set(side * 0.46, 1.18, 0.04);
      const upper = new THREE.Mesh(new THREE.CylinderGeometry(0.068, 0.062, 0.56, 10), limbMat);
      upper.position.set(side * 0.05, -0.26, 0);
      upper.rotation.z = side * 0.14;
      upper.castShadow = true;
      pivot.add(upper);
      const hand = new THREE.Mesh(new THREE.SphereGeometry(0.088, 10, 8), limbMat);
      hand.position.set(side * 0.09, -0.54, 0.02);
      pivot.add(hand);
      return pivot;
    }
    const armL = makeArm(-1), armR = makeArm(1);
    kanshanBodyGroup.add(armL, armR);

    // Articulated sturdy charcoal legs + rounded feet (pivoted at hip)
    function makeLeg(side) {
      const pivot = new THREE.Group();
      pivot.position.set(side * 0.21, 0.44, 0);
      const shin = new THREE.Mesh(new THREE.CylinderGeometry(0.085, 0.075, 0.36, 10), limbMat);
      shin.position.y = -0.18;
      shin.castShadow = true;
      pivot.add(shin);
      const foot = new THREE.Mesh(new THREE.SphereGeometry(0.11, 12, 10), limbMat);
      foot.scale.set(0.95, 0.65, 1.38);
      foot.position.set(0, -0.37, 0.05);
      foot.castShadow = true;
      pivot.add(foot);
      return pivot;
    }
    const legL = makeLeg(-1), legR = makeLeg(1);
    kanshanBodyGroup.add(legL, legR);

    // Soft grounded contact shadow disc
    const contactShadow = new THREE.Mesh(
      new THREE.CircleGeometry(0.62, 24),
      new THREE.MeshBasicMaterial({ color: 0x1d3a34, transparent: true, opacity: 0.22 })
    );
    contactShadow.rotation.x = -Math.PI / 2;
    contactShadow.position.y = 0.06;
    kanshan.add(contactShadow);

    kanshan.position.set(0, 0, 1.0);
    kanshan.scale.setScalar(0.92);
    kanshan.traverse(ch => { if (ch.isMesh) ch.userData.isKanshan = true; });
    scene.add(kanshan);

    // Cute speech bubble element projecting above Liu Kanshan
    const speechEl = document.createElement("div");
    speechEl.className = "k3d-speech";
    labelsHost.appendChild(speechEl);
    let speechTimer = null;
    let lineIdx = 0;
    function say(text, duration) {
      speechEl.textContent = text;
      speechEl.classList.add("show");
      clearTimeout(speechTimer);
      speechTimer = setTimeout(() => speechEl.classList.remove("show"), duration || 3200);
    }
    setTimeout(() => say("你好，点一下地面或任意地标，我带你去看看。", 4200), 600);

    // Footstep dust puffs pool
    const dustPool = [];
    const dustGeo = new THREE.SphereGeometry(0.12, 8, 6);
    function spawnDust(x, z) {
      const m = new THREE.Mesh(dustGeo, new THREE.MeshBasicMaterial({ color: 0xf4f2e8, transparent: true, opacity: 0.6 }));
      m.position.set(x + (Math.random() - 0.5) * 0.25, 0.14, z + (Math.random() - 0.5) * 0.25);
      m.userData.life = 0;
      scene.add(m);
      dustPool.push(m);
    }

    // ===== Movement, Controls & Camera State =====
    const keys = {};
    const joyVec = { x: 0, y: 0 };
    let moveTarget = null;       // { x, z }
    let autoOpenIdx = -1;        // station to auto-open on arrival
    let nearStationIdx = -1;
    let walkPhase = 0;
    let dustClock = 0;
    let jumpAnim = 0;
    let targetRingLife = 0;

    let camYaw = 0;              // radians around Y
    let camZoom = isPortraitInit ? 1.56 : (isMobileInit ? 1.18 : 1.0);
    let isNight = false;
    let nightBlend = 0;
    let isPaused = false;

    const raycaster = new THREE.Raycaster();
    const pointerNdc = new THREE.Vector2();

    function walkToStation(idx, autoOpen) {
      const st = STATIONS[idx];
      if (!st) return;
      moveTarget = { x: st.entryX, z: st.entryZ };
      autoOpenIdx = autoOpen ? idx : -1;
      targetRing.position.set(st.entryX, 0.08, st.entryZ);
      targetRingLife = 1.0;
      say(`去「${st.name} · ${st.place}」看看…`, 2200);
    }

    // Keyboard input
    function onKeyDown(e) {
      if (isPaused) return;
      const tag = (e.target && e.target.tagName) || "";
      if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT") return;
      const k = e.key.toLowerCase();
      if (["w", "a", "s", "d", "arrowup", "arrowdown", "arrowleft", "arrowright"].includes(k)) {
        keys[k] = true;
        moveTarget = null;
        autoOpenIdx = -1;
      } else if ((k === "enter" || k === "e" || k === " ") && nearStationIdx >= 0) {
        e.preventDefault();
        triggerOpenStation(nearStationIdx);
      }
    }
    function onKeyUp(e) {
      keys[e.key.toLowerCase()] = false;
    }
    window.addEventListener("keydown", onKeyDown);
    window.addEventListener("keyup", onKeyUp);

    // Pointer: click/tap to walk or click landmark, drag to gently orbit camera
    let pDown = false, pMoved = false, pStartX = 0, pStartY = 0, lastPX = 0;
    const domEl = renderer.domElement;

    function handlePointerDown(clientX, clientY) {
      pDown = true; pMoved = false;
      pStartX = lastPX = clientX; pStartY = clientY;
    }
    function handlePointerMove(clientX, clientY) {
      if (!pDown) return;
      const dx = clientX - lastPX;
      if (Math.hypot(clientX - pStartX, clientY - pStartY) > 7) pMoved = true;
      if (pMoved) {
        camYaw -= dx * 0.0065;
        lastPX = clientX;
      }
    }
    function handlePointerUp(clientX, clientY) {
      if (!pDown) return;
      pDown = false;
      if (pMoved) return;
      // Raycast tap/click
      const rect = domEl.getBoundingClientRect();
      pointerNdc.x = ((clientX - rect.left) / rect.width) * 2 - 1;
      pointerNdc.y = -((clientY - rect.top) / rect.height) * 2 + 1;
      raycaster.setFromCamera(pointerNdc, camera);

      // 1. Check Liu Kanshan click
      const kHits = raycaster.intersectObject(kanshan, true);
      if (kHits.length) {
        jumpAnim = 1.0;
        say(KANSHAN_LINES[lineIdx++ % KANSHAN_LINES.length], 3200);
        return;
      }
      // 2. Check landmarks click
      const stHits = raycaster.intersectObjects(clickableMeshes, false);
      if (stHits.length) {
        const sIdx = stHits[0].object.userData.stationIdx;
        if (typeof sIdx === "number") {
          walkToStation(sIdx, true);
          return;
        }
      }
      // 3. Check walkable ground
      const gHits = raycaster.intersectObjects([groundMesh, plaza], false);
      if (gHits.length) {
        const pt = gHits[0].point;
        const r = Math.hypot(pt.x, pt.z);
        const maxR = 12.6;
        const gx = r > maxR ? (pt.x / r) * maxR : pt.x;
        const gz = r > maxR ? (pt.z / r) * maxR : pt.z;
        moveTarget = { x: gx, z: gz };
        autoOpenIdx = -1;
        targetRing.position.set(gx, 0.08, gz);
        targetRingLife = 1.0;
      }
    }

    domEl.addEventListener("mousedown", e => { if (e.button === 0 || e.button === 2) handlePointerDown(e.clientX, e.clientY); });
    window.addEventListener("mousemove", e => handlePointerMove(e.clientX, e.clientY));
    window.addEventListener("mouseup", e => handlePointerUp(e.clientX, e.clientY));
    domEl.addEventListener("contextmenu", e => e.preventDefault());
    domEl.addEventListener("wheel", e => {
      e.preventDefault();
      camZoom = Math.max(0.72, Math.min(1.48, camZoom + e.deltaY * 0.0006));
    }, { passive: false });

    // Touch events on canvas
    let touchId = null;
    domEl.addEventListener("touchstart", e => {
      if (touchId !== null || !e.changedTouches.length) return;
      const t = e.changedTouches[0];
      touchId = t.identifier;
      handlePointerDown(t.clientX, t.clientY);
    }, { passive: true });
    domEl.addEventListener("touchmove", e => {
      for (const t of e.changedTouches) {
        if (t.identifier === touchId) {
          handlePointerMove(t.clientX, t.clientY);
        }
      }
    }, { passive: true });
    domEl.addEventListener("touchend", e => {
      for (const t of e.changedTouches) {
        if (t.identifier === touchId) {
          touchId = null;
          handlePointerUp(t.clientX, t.clientY);
        }
      }
    });

    function triggerOpenStation(idx) {
      jumpAnim = 1.0;
      autoOpenIdx = -1;
      moveTarget = null;
      setTimeout(() => onOpenStation(idx), 160);
    }

    // ===== Resize =====
    function resize() {
      const w = container.clientWidth || window.innerWidth;
      const h = container.clientHeight || window.innerHeight;
      const asp = w / h;
      const portrait = asp < 0.8;
      camera.fov = portrait ? 52 : (w <= 820 ? 46 : 40);
      camera.aspect = asp;
      camera.updateProjectionMatrix();
      camZoom = portrait ? 1.56 : (w <= 820 ? 1.18 : 1.0);
      renderer.setSize(w, h);
    }
    window.addEventListener("resize", resize);

    // ===== Main Loop =====
    let prevT = performance.now();
    let rafId = 0;
    const camLookTarget = new THREE.Vector3(0, 1.0, 0);
    const camDesiredPos = new THREE.Vector3(0, 13.5, 16.5);
    const projVec = new THREE.Vector3();

    const daySkyTop = new THREE.Color(0x8bbdb5), nightSkyTop = new THREE.Color(0x071312);
    const daySkyBot = new THREE.Color(0xecf2e8), nightSkyBot = new THREE.Color(0x142f2b);
    const daySunCol = new THREE.Color(0xfff1d6), nightSunCol = new THREE.Color(0x6da8ab);
    const dayLakeCol = new THREE.Color(0x4d8e87), nightLakeCol = new THREE.Color(0x0d2523);
    const dayMeadowCol = new THREE.Color(0x7ba991), nightMeadowCol = new THREE.Color(0x27473e);

    function tick(now) {
      if (isPaused) { rafId = 0; return; }
      rafId = requestAnimationFrame(tick);
      const dt = Math.min((now - prevT) / 1000, 0.05);
      prevT = now;
      const tSec = now * 0.001;

      // 1. Day/Night smooth blend
      const targetNight = isNight ? 1 : 0;
      if (Math.abs(nightBlend - targetNight) > 0.001) {
        nightBlend += (targetNight - nightBlend) * Math.min(1, dt * 3.5);
        scene.background.copy(dayFogColor).lerp(nightFogColor, nightBlend);
        scene.fog.color.copy(scene.background);
        skyUniforms.topColor.value.copy(daySkyTop).lerp(nightSkyTop, nightBlend);
        skyUniforms.bottomColor.value.copy(daySkyBot).lerp(nightSkyBot, nightBlend);
        sunLight.color.copy(daySunCol).lerp(nightSunCol, nightBlend);
        sunLight.intensity = 0.96 - nightBlend * 0.70;
        hemiLight.intensity = 0.62 - nightBlend * 0.40;
        fillLight.intensity = 0.24 - nightBlend * 0.14;
        lakeMat.color.copy(dayLakeCol).lerp(nightLakeCol, nightBlend);
        meadowMat.color.copy(dayMeadowCol).lerp(nightMeadowCol, nightBlend);
        starMat.opacity = nightBlend * 0.92;
        moteMat.opacity = 0.42 + nightBlend * 0.58;
        lanternGlowMats.forEach(m => { m.emissiveIntensity = 0.55 + nightBlend * 1.95; });
        nightPointLights.forEach(l => { l.intensity = 0.25 + nightBlend * 2.55; });
      }

      // 2. Determine velocity from keyboard / joystick / click target
      let vx = 0, vz = 0;
      const kbX = (keys["d"] || keys["arrowright"] ? 1 : 0) - (keys["a"] || keys["arrowleft"] ? 1 : 0);
      const kbY = (keys["s"] || keys["arrowdown"] ? 1 : 0) - (keys["w"] || keys["arrowup"] ? 1 : 0);
      let inX = kbX + joyVec.x;
      let inY = kbY + joyVec.y;
      const inLen = Math.hypot(inX, inY);
      const speed = 5.4;

      if (inLen > 0.08) {
        moveTarget = null;
        autoOpenIdx = -1;
        const norm = Math.min(1, inLen);
        inX = (inX / inLen) * norm;
        inY = (inY / inLen) * norm;
        // Align with camera yaw
        const c = Math.cos(camYaw), s = Math.sin(camYaw);
        vx = (inX * c + inY * s) * speed;
        vz = (-inX * s + inY * c) * speed;
      } else if (moveTarget) {
        const dx = moveTarget.x - kanshan.position.x;
        const dz = moveTarget.z - kanshan.position.z;
        const dist = Math.hypot(dx, dz);
        if (dist < 0.28) {
          moveTarget = null;
          if (autoOpenIdx >= 0) {
            triggerOpenStation(autoOpenIdx);
          }
        } else {
          const spd = Math.min(speed, dist * 4.5 + 1.2);
          vx = (dx / dist) * spd;
          vz = (dz / dist) * spd;
        }
      }

      const curSpeed = Math.hypot(vx, vz);
      if (curSpeed > 0.05) {
        let nx = kanshan.position.x + vx * dt;
        let nz = kanshan.position.z + vz * dt;
        // Soft island edge clamp
        const r = Math.hypot(nx, nz);
        if (r > 12.8) { nx = (nx / r) * 12.8; nz = (nz / r) * 12.8; }
        // Gentle building avoidance
        STATIONS.forEach(st => {
          const bdx = nx - st.x, bdz = nz - st.z;
          const bd = Math.hypot(bdx, bdz);
          if (bd < st.blockR && bd > 0.001) {
            nx = st.x + (bdx / bd) * st.blockR;
            nz = st.z + (bdz / bd) * st.blockR;
          }
        });
        kanshan.position.x = nx;
        kanshan.position.z = nz;

        // Smooth facing rotation (+Z is Liu Kanshan's front)
        const desiredYaw = Math.atan2(vx, vz);
        let diff = desiredYaw - kanshan.rotation.y;
        while (diff > Math.PI) diff -= Math.PI * 2;
        while (diff < -Math.PI) diff += Math.PI * 2;
        kanshan.rotation.y += diff * Math.min(1, dt * 11);

        // Cute brisk walk cycle + dust puffs
        walkPhase += dt * 12.5;
        const stride = Math.sin(walkPhase);
        const hop = Math.abs(Math.sin(walkPhase)) * 0.22;
        legL.rotation.x = stride * 0.65;
        legR.rotation.x = -stride * 0.65;
        armL.rotation.x = -stride * 0.55;
        armR.rotation.x = stride * 0.55;
        kanshanBodyGroup.position.y = hop;
        kanshanBodyGroup.rotation.z = stride * 0.06;
        kanshanBodyGroup.rotation.x = 0.08;
        tail.rotation.y = stride * 0.35;
        contactShadow.scale.setScalar(1 - hop * 0.55);

        dustClock += dt;
        if (dustClock > 0.16) {
          dustClock = 0;
          spawnDust(kanshan.position.x, kanshan.position.z);
        }
      } else {
        // Gentle idle breath
        legL.rotation.x *= 0.85;
        legR.rotation.x *= 0.85;
        armL.rotation.x *= 0.85;
        armR.rotation.x *= 0.85;
        kanshanBodyGroup.rotation.z *= 0.85;
        kanshanBodyGroup.rotation.x *= 0.85;
        const breath = Math.sin(tSec * 2.4) * 0.025;
        kanshanBodyGroup.scale.set(1 - breath * 0.5, 1 + breath, 1 - breath * 0.5);
        kanshanBodyGroup.position.y = 0;
        earL.rotation.z = 0.14 + Math.sin(tSec * 1.9) * 0.03;
        earR.rotation.z = -0.14 - Math.sin(tSec * 1.9) * 0.03;
        contactShadow.scale.setScalar(1);
      }

      // Celebratory jump bounce
      if (jumpAnim > 0) {
        jumpAnim = Math.max(0, jumpAnim - dt * 2.3);
        const jh = Math.sin(jumpAnim * Math.PI) * 0.85;
        kanshanBodyGroup.position.y += jh;
        armL.rotation.z = -Math.sin(jumpAnim * Math.PI) * 0.9;
        armR.rotation.z = Math.sin(jumpAnim * Math.PI) * 0.9;
      } else {
        armL.rotation.z *= 0.85;
        armR.rotation.z *= 0.85;
      }

      // 3. Proximity detection to the 5 stations
      let closestIdx = -1, closestDist = 2.65;
      stationObjects.forEach(so => {
        const d = Math.hypot(kanshan.position.x - so.st.entryX, kanshan.position.z - so.st.entryZ);
        const active = d < 2.65;
        if (d < closestDist) { closestDist = d; closestIdx = so.st.idx; }
        const pulse = 1 + Math.sin(tSec * 3.2 + so.st.idx) * 0.06;
        so.ringOuter.scale.setScalar(active ? pulse * 1.15 : pulse);
        so.ringOuter.material.opacity = active ? 0.92 : 0.48;
        so.ringFill.material.opacity = active ? 0.28 : 0.10;
        so.aura.material.opacity = active ? (0.18 + Math.sin(tSec * 4) * 0.05) : 0.07;
        so.lbl.classList.toggle("near", active);
      });
      if (closestIdx !== nearStationIdx) {
        nearStationIdx = closestIdx;
        onNearChange(nearStationIdx >= 0 ? STATIONS[nearStationIdx] : null);
      }

      // 4. Target ring ripple
      if (targetRingLife > 0) {
        targetRingLife = Math.max(0, targetRingLife - dt * 1.4);
        targetRing.material.opacity = targetRingLife * 0.7;
        targetRing.scale.setScalar(1 + (1 - targetRingLife) * 0.9);
      }

      // 5. Ambient animations
      trees.forEach(tr => {
        tr.rotation.z = Math.sin(tSec * 1.1 + tr.userData.phase) * 0.022;
      });
      clouds.forEach(c => {
        c.position.x = c.userData.baseX + Math.sin(tSec * 0.08 * c.userData.speed) * 5.5;
      });
      rippleRings.forEach((rr, i) => {
        const s = 1 + ((tSec * 0.12 + i * 0.33) % 1) * 0.12;
        rr.scale.setScalar(s);
      });
      animRefs.astrolabeRings.forEach(rg => {
        rg.rotation.y += dt * rg.userData.sp;
        rg.rotation.x += dt * rg.userData.sp * 0.35;
      });
      animRefs.ideaOrbs.forEach(o => {
        o.position.y = o.userData.baseY + Math.sin(tSec * 2.0 + o.userData.phase) * 0.16;
        o.rotation.y += dt * 0.9;
      });
      animRefs.lanterns.forEach((l, i) => {
        l.rotation.z = Math.sin(tSec * 1.6 + i) * 0.06;
      });
      animRefs.smokePuffs.forEach(p => {
        const cyc = (tSec * 0.35 + p.userData.phase) % 1;
        p.position.y = 3.15 + cyc * 1.65;
        p.scale.setScalar(0.65 + cyc * 1.0);
        p.material.opacity = Math.sin(cyc * Math.PI) * 0.5;
      });
      // Motes gentle drift
      const mArr = moteGeo.attributes.position.array;
      for (let i = 0; i < moteCount; i++) {
        const ms = moteSeed[i];
        mArr[i * 3 + 1] = ms.y0 + Math.sin(tSec * ms.sp + i) * 0.45;
      }
      moteGeo.attributes.position.needsUpdate = true;

      // Dust puffs update
      for (let i = dustPool.length - 1; i >= 0; i--) {
        const dp = dustPool[i];
        dp.userData.life += dt * 2.2;
        if (dp.userData.life >= 1) {
          scene.remove(dp);
          dp.material.dispose();
          dustPool.splice(i, 1);
        } else {
          dp.position.y += dt * 0.45;
          dp.scale.setScalar(1 + dp.userData.life * 0.8);
          dp.material.opacity = (1 - dp.userData.life) * 0.55;
        }
      }

      // 6. Smooth Camera Follow
      const distBack = 15.8 * camZoom;
      const distUp = 12.6 * camZoom;
      camDesiredPos.set(
        kanshan.position.x * 0.55 + Math.sin(camYaw) * distBack,
        distUp,
        kanshan.position.z * 0.55 + Math.cos(camYaw) * distBack
      );
      camera.position.lerp(camDesiredPos, Math.min(1, dt * 4.8));
      camLookTarget.lerp(new THREE.Vector3(kanshan.position.x * 0.72, 1.05, kanshan.position.z * 0.72), Math.min(1, dt * 5.2));
      camera.lookAt(camLookTarget);

      renderer.render(scene, camera);

      // 7. Project floating 3D -> 2D labels (clamped safely inside viewport edges on mobile)
      const cw = container.clientWidth || window.innerWidth;
      const ch = container.clientHeight || window.innerHeight;
      const padX = cw <= 500 ? 48 : 74;
      const padTop = cw <= 500 ? 78 : 66;
      const padBot = cw <= 500 ? 120 : 88;
      stationObjects.forEach(so => {
        projVec.copy(so.labelAnchor).project(camera);
        if (projVec.z > 1) {
          so.lbl.style.opacity = "0";
          so.lbl.style.pointerEvents = "none";
        } else {
          const rawX = (projVec.x * 0.5 + 0.5) * cw;
          const rawY = (-projVec.y * 0.5 + 0.5) * ch;
          const sx = Math.max(padX, Math.min(cw - padX, rawX));
          const sy = Math.max(padTop, Math.min(ch - padBot, rawY));
          so.lbl.style.opacity = "1";
          so.lbl.style.pointerEvents = "auto";
          so.lbl.style.transform = `translate(-50%, -50%) translate3d(${sx.toFixed(1)}px, ${sy.toFixed(1)}px, 0)`;
        }
      });

      // Project Liu Kanshan speech bubble
      if (speechEl.classList.contains("show")) {
        projVec.set(kanshan.position.x, 2.55, kanshan.position.z).project(camera);
        const sx = (projVec.x * 0.5 + 0.5) * cw;
        const sy = (-projVec.y * 0.5 + 0.5) * ch;
        speechEl.style.transform = `translate(-50%, -100%) translate3d(${sx.toFixed(1)}px, ${sy.toFixed(1)}px, 0)`;
      }
    }

    rafId = requestAnimationFrame(tick);

    return {
      STATIONS,
      walkToStation,
      setJoystick(x, y) { joyVec.x = x; joyVec.y = y; },
      toggleNight() {
        isNight = !isNight;
        onModeChange(isNight);
        say(isNight ? "夜色落下来了，月下圆亭和小屋都亮灯了。" : "天色亮了，风里都是山青色。", 2600);
        return isNight;
      },
      setNight(v) {
        isNight = !!v;
        onModeChange(isNight);
      },
      enterCurrent() {
        if (nearStationIdx >= 0) triggerOpenStation(nearStationIdx);
      },
      pause() { isPaused = true; },
      resume() {
        if (!isPaused) return;
        isPaused = false;
        prevT = performance.now();
        resize();
        if (!rafId) rafId = requestAnimationFrame(tick);
      },
      say,
      resetView() {
        camYaw = 0;
        camZoom = window.innerWidth <= 820 ? 1.18 : 1.0;
        moveTarget = { x: 0, z: 1.0 };
        autoOpenIdx = -1;
      }
    };
  }

  global.Kanshan3D = { create: createKanshanWorld, STATIONS };
})(window);
