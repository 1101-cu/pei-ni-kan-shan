/* ============================================================================
 * 《陪你看山》3D 青绿浮岛微缩沙盘引擎 v2（固定上帝视角 · 宋代青绿山水美学）
 * 100% 本地 Three.js r147 + 程序化手绘质感贴图，零外部 CDN 依赖
 * ============================================================================ */
(function (global) {
  "use strict";

  const STATIONS = [
    {
      idx: 0,
      name: "围读",
      place: "青绿书阁",
      hint: "五座山发布前围读 · 改写与知乎讨论对照",
      x: -7.5, z: -4.2,
      entryX: -5.3, entryZ: -2.6,
      blockR: 2.25,
      color: 0x2e6460,
      hex: "#2E6460"
    },
    {
      idx: 1,
      name: "深夜圆桌",
      place: "月下圆亭",
      hint: "五座山 1v1 倾诉 · 随机匹配陌生人双人桌",
      x: -2.5, z: -8.1,
      entryX: -1.8, entryZ: -5.4,
      blockR: 2.1,
      color: 0xd97d3a,
      hex: "#D27536"
    },
    {
      idx: 2,
      name: "Idea 开源社区",
      place: "灵感共创树",
      hint: "创意版 GitHub · Fork 派生、Issue 讨论与 PR 共创",
      x: 7.7, z: -3.9,
      entryX: 5.5, entryZ: -2.4,
      blockR: 2.2,
      color: 0x4f8c56,
      hex: "#4A8652"
    },
    {
      idx: 3,
      name: "桌宠与日记",
      place: "看山小屋",
      hint: "透明桌宠互动 · 5 角色切换与本机内心日记",
      x: -6.7, z: 5.3,
      entryX: -4.5, entryZ: 3.6,
      blockR: 2.25,
      color: 0xc85a48,
      hex: "#C85A48"
    },
    {
      idx: 4,
      name: "模型分配师",
      place: "星盘观星台",
      hint: "多模型分岗协同 · Token 与耗时降本可视化",
      x: 6.7, z: 5.3,
      entryX: 4.5, entryZ: 3.6,
      blockR: 2.2,
      color: 0x2f758a,
      hex: "#2B6F84"
    },
    {
      idx: 5,
      name: "漂流信封",
      place: "漂流渡口",
      hint: "写信投入漂流瓶 · AI 语义分析让合适的人双向换信",
      x: 2.8, z: -8.0,
      entryX: 2.0, entryZ: -5.4,
      blockR: 2.05,
      color: 0xb94a3e,
      hex: "#B94A3E"
    }
  ];

  const KANSHAN_LINES = [
    "嗯，我在呢。点一下你想去的建筑吧。",
    "月下圆亭旁边多了座漂流渡口，去投一封漂流信吗？",
    "青绿书阁的窗亮着，去围读草稿吗？",
    "月下圆亭沏好了热茶，随时可以坐一会儿。",
    "灵感共创树又结出新点子了，去逛逛吧。"
  ];

  // ===== Procedural Painterly Canvas Textures (Zero External Assets) =====
  function makeCanvasTex(size, drawFn) {
    const c = document.createElement("canvas");
    c.width = c.height = size;
    const ctx = c.getContext("2d");
    drawFn(ctx, size);
    const tex = new global.THREE.CanvasTexture(c);
    tex.encoding = global.THREE.sRGBEncoding;
    tex.anisotropy = 4;
    return tex;
  }

  function createGlowSpriteTexture() {
    return makeCanvasTex(64, (ctx, s) => {
      const c = s / 2;
      const g = ctx.createRadialGradient(c, c, 0, c, c, c);
      g.addColorStop(0, "rgba(255,252,235,1)");
      g.addColorStop(0.32, "rgba(255,232,158,0.85)");
      g.addColorStop(0.7, "rgba(255,214,120,0.22)");
      g.addColorStop(1, "rgba(255,214,120,0)");
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, s, s);
    });
  }

  function createMeadowTexture() {
    return makeCanvasTex(512, (ctx, s) => {
      // Sunlit center -> richer moss edge watercolor gradient
      const g = ctx.createRadialGradient(s * 0.5, s * 0.48, s * 0.06, s * 0.5, s * 0.5, s * 0.52);
      g.addColorStop(0, "#97c49f");
      g.addColorStop(0.45, "#78ae8a");
      g.addColorStop(0.82, "#599273");
      g.addColorStop(1, "#41775e");
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, s, s);

      // Soft painterly moss dabs
      for (let i = 0; i < 360; i++) {
        const x = Math.random() * s, y = Math.random() * s;
        const r = 6 + Math.random() * 24;
        ctx.fillStyle = i % 3 === 0 ? "rgba(182,218,176,0.16)" : (i % 3 === 1 ? "rgba(62,115,92,0.14)" : "rgba(225,235,195,0.10)");
        ctx.beginPath();
        ctx.arc(x, y, r, 0, Math.PI * 2);
        ctx.fill();
      }
      // Subtle wildflowers (warm cream, soft apricot, blossom pink)
      const fCols = ["#fff8df", "#ffdca6", "#f7c9c2", "#e8f7e4"];
      for (let i = 0; i < 120; i++) {
        const ang = Math.random() * Math.PI * 2;
        const rad = s * (0.14 + Math.random() * 0.33);
        const x = s * 0.5 + Math.cos(ang) * rad;
        const y = s * 0.5 + Math.sin(ang) * rad;
        ctx.fillStyle = fCols[i % fCols.length];
        ctx.beginPath();
        ctx.arc(x, y, 1.5 + Math.random() * 1.4, 0, Math.PI * 2);
        ctx.fill();
      }
    });
  }

  function createPlazaTexture() {
    return makeCanvasTex(512, (ctx, s) => {
      const cx = s / 2, cy = s / 2;
      const g = ctx.createRadialGradient(cx, cy, 12, cx, cy, s * 0.5);
      g.addColorStop(0, "#f8f3e6");
      g.addColorStop(0.65, "#efe6d2");
      g.addColorStop(1, "#ddd3bd");
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, s, s);

      // Concentric carved stone rings & subtle radial seams
      ctx.strokeStyle = "rgba(130, 122, 102, 0.25)";
      ctx.lineWidth = 2;
      [0.14, 0.28, 0.41, 0.48].forEach(f => {
        ctx.beginPath(); ctx.arc(cx, cy, s * f, 0, Math.PI * 2); ctx.stroke();
      });
      for (let i = 0; i < 16; i++) {
        const a = (i / 16) * Math.PI * 2;
        ctx.beginPath();
        ctx.moveTo(cx + Math.cos(a) * s * 0.14, cy + Math.sin(a) * s * 0.14);
        ctx.lineTo(cx + Math.cos(a) * s * 0.48, cy + Math.sin(a) * s * 0.48);
        ctx.stroke();
      }
      // Subtle jade & gold inlay ring
      ctx.strokeStyle = "rgba(46, 100, 96, 0.42)";
      ctx.lineWidth = 6;
      ctx.beginPath(); ctx.arc(cx, cy, s * 0.37, 0, Math.PI * 2); ctx.stroke();
      ctx.strokeStyle = "rgba(210, 174, 100, 0.55)";
      ctx.lineWidth = 2;
      ctx.beginPath(); ctx.arc(cx, cy, s * 0.34, 0, Math.PI * 2); ctx.stroke();

      // Delicate 8-petal center compass motif
      ctx.fillStyle = "rgba(200, 90, 72, 0.28)";
      for (let i = 0; i < 8; i++) {
        const a = (i / 8) * Math.PI * 2;
        ctx.save();
        ctx.translate(cx, cy);
        ctx.rotate(a);
        ctx.beginPath();
        ctx.moveTo(0, -6);
        ctx.lineTo(7, -26);
        ctx.lineTo(0, -44);
        ctx.lineTo(-7, -26);
        ctx.closePath();
        ctx.fill();
        ctx.restore();
      }
      ctx.fillStyle = "rgba(46, 100, 96, 0.45)";
      ctx.beginPath(); ctx.arc(cx, cy, 12, 0, Math.PI * 2); ctx.fill();
    });
  }

  function createWaterTexture() {
    const tex = makeCanvasTex(512, (ctx, s) => {
      const g = ctx.createRadialGradient(s * 0.5, s * 0.5, s * 0.08, s * 0.5, s * 0.5, s * 0.5);
      g.addColorStop(0, "#64b6b0");
      g.addColorStop(0.28, "#3a8d8e");
      g.addColorStop(0.65, "#286e75");
      g.addColorStop(1, "#1c4f59");
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, s, s);

      // Gentle mineral-water wave caustics
      ctx.strokeStyle = "rgba(225, 250, 245, 0.14)";
      ctx.lineWidth = 2;
      for (let i = 0; i < 90; i++) {
        const x = Math.random() * s, y = Math.random() * s;
        const w = 16 + Math.random() * 44;
        ctx.beginPath();
        ctx.arc(x, y, w * 0.4, 0.15 * Math.PI, 0.85 * Math.PI);
        ctx.stroke();
      }
    });
    return tex;
  }

  function createRoofTexture(baseHex, ribHex) {
    const tex = makeCanvasTex(256, (ctx, s) => {
      ctx.fillStyle = baseHex;
      ctx.fillRect(0, 0, s, s);
      // Glazed tile flutes
      for (let x = 0; x < s; x += 16) {
        ctx.fillStyle = ribHex;
        ctx.fillRect(x, 0, 4, s);
        ctx.fillStyle = "rgba(255,255,255,0.08)";
        ctx.fillRect(x + 4, 0, 3, s);
      }
      for (let y = 0; y < s; y += 22) {
        ctx.fillStyle = "rgba(0,0,0,0.12)";
        ctx.fillRect(0, y, s, 2);
      }
    });
    tex.wrapS = tex.wrapT = global.THREE.RepeatWrapping;
    tex.repeat.set(3, 2);
    return tex;
  }

  function createKanshanWorld(opts) {
    const THREE = global.THREE;
    if (!THREE) return null;

    const container = opts.container;
    const labelsHost = opts.labelsHost;
    const onOpenStation = opts.onOpenStation || function () {};
    const onNearChange = opts.onNearChange || function () {};
    const onModeChange = opts.onModeChange || function () {};

    let renderer;
    try {
      renderer = new THREE.WebGLRenderer({ antialias: true, alpha: false, powerPreference: "high-performance" });
    } catch (e) {
      return null;
    }

    const isMobileInit = window.innerWidth <= 820;
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    renderer.outputEncoding = THREE.sRGBEncoding;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.08;
    container.innerHTML = "";
    container.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    const dayFogColor = new THREE.Color(0xcce4df);
    const nightFogColor = new THREE.Color(0x0b1c1f);
    scene.background = dayFogColor.clone();
    scene.fog = new THREE.FogExp2(dayFogColor.getHex(), 0.0024);

    const camera = new THREE.PerspectiveCamera(33, 1.6, 0.5, 260);

    // ===== Weighted Spring God's-Eye Diorama Camera (Steady Framing + Gentle Living Parallax & Focus Zoom) =====
    let baseCamDist = 42.5;
    let baseCamElev = 49 * Math.PI / 180;
    let userZoom = 1.0;          // gentle wheel zoom [0.84 .. 1.14]
    let targetYaw = 0;           // discrete 45-deg step orbit (no dizzy dragging!)
    let curYaw = 0;
    let mouseParX = 0, mouseParY = 0;
    const curCamPos = new THREE.Vector3(0, 32, 28);
    const curLookAt = new THREE.Vector3(0, 0.25, 0.35);

    function computeCameraMetrics() {
      const w = container.clientWidth || window.innerWidth;
      const h = container.clientHeight || window.innerHeight;
      const asp = Math.max(0.38, w / Math.max(1, h));
      const isPortrait = asp < 0.78;
      const fovDeg = isPortrait ? 40 : 32;
      const halfTan = Math.tan((fovDeg * Math.PI) / 360);
      const halfWorldW = isPortrait ? 14.8 : 18.8;
      const halfWorldH = isPortrait ? 15.8 : 13.4;
      baseCamDist = Math.max(halfWorldW / (halfTan * asp), halfWorldH / halfTan);
      baseCamElev = (isPortrait ? 52 : 49) * Math.PI / 180;
      camera.fov = fovDeg;
      camera.aspect = asp;
      camera.updateProjectionMatrix();
      renderer.setSize(w, h);
    }
    computeCameraMetrics();
    curCamPos.set(0, baseCamDist * Math.sin(baseCamElev), baseCamDist * Math.cos(baseCamElev) + 0.6);
    camera.position.copy(curCamPos);
    camera.lookAt(curLookAt);
    window.addEventListener("resize", computeCameraMetrics);

    // ===== Sculpted Sunlight & Rim Lighting =====
    const hemiLight = new THREE.HemisphereLight(0xfff9ee, 0x2c594e, 0.66);
    scene.add(hemiLight);

    const sunLight = new THREE.DirectionalLight(0xfff0cf, 1.28);
    sunLight.position.set(18, 30, 16);
    sunLight.castShadow = true;
    const smSize = isMobileInit ? 1024 : 2048;
    sunLight.shadow.mapSize.set(smSize, smSize);
    sunLight.shadow.camera.near = 4;
    sunLight.shadow.camera.far = 85;
    const sc = 22;
    sunLight.shadow.camera.left = -sc;
    sunLight.shadow.camera.right = sc;
    sunLight.shadow.camera.top = sc;
    sunLight.shadow.camera.bottom = -sc;
    sunLight.shadow.bias = -0.0004;
    scene.add(sunLight);

    const rimLight = new THREE.DirectionalLight(0xffcfa2, 0.42);
    rimLight.position.set(-18, 13, -16);
    scene.add(rimLight);

    // ===== Sky Dome with Song-Dynasty Celadon-Gold Horizon =====
    const skyUniforms = {
      topColor: { value: new THREE.Color(0x6daeb0) },
      bottomColor: { value: new THREE.Color(0xeef3e5) },
      offset: { value: 12 },
      exponent: { value: 0.62 }
    };
    const skyMat = new THREE.ShaderMaterial({
      uniforms: skyUniforms,
      vertexShader: "varying vec3 vW; void main(){ vec4 w=modelMatrix*vec4(position,1.0); vW=w.xyz; gl_Position=projectionMatrix*viewMatrix*w; }",
      fragmentShader: "uniform vec3 topColor; uniform vec3 bottomColor; uniform float offset; uniform float exponent; varying vec3 vW; void main(){ float h=normalize(vW+vec3(0.0,offset,0.0)).y; gl_FragColor=vec4(mix(bottomColor,topColor,max(pow(max(h,0.0),exponent),0.0)),1.0); }",
      side: THREE.BackSide,
      depthWrite: false
    });
    scene.add(new THREE.Mesh(new THREE.SphereGeometry(145, 24, 16), skyMat));

    // Twinkling Starfield (visible at night)
    const starPositions = [];
    for (let i = 0; i < 280; i++) {
      const th = Math.random() * Math.PI * 2;
      const ph = Math.random() * Math.PI * 0.45 + 0.06;
      const r = 115;
      starPositions.push(r * Math.cos(ph) * Math.cos(th), r * Math.sin(ph) + 10, r * Math.cos(ph) * Math.sin(th));
    }
    const glowSpriteTex = createGlowSpriteTexture();
    const starGeo = new THREE.BufferGeometry();
    starGeo.setAttribute("position", new THREE.Float32BufferAttribute(starPositions, 3));
    const starMat = new THREE.PointsMaterial({ color: 0xfff3cf, map: glowSpriteTex, size: 1.5, transparent: true, opacity: 0, depthWrite: false, blending: THREE.AdditiveBlending, fog: false });
    scene.add(new THREE.Points(starGeo, starMat));

    // ===== Shimmering Jade Lake =====
    const waterTex = createWaterTexture();
    const lakeMat = new THREE.MeshStandardMaterial({
      map: waterTex,
      color: 0xffffff,
      roughness: 0.22,
      metalness: 0.14
    });
    const lake = new THREE.Mesh(new THREE.CircleGeometry(125, 64), lakeMat);
    lake.rotation.x = -Math.PI / 2;
    lake.position.y = -0.78;
    lake.receiveShadow = true;
    scene.add(lake);

    // Animated concentric shoreline water ripples
    const rippleRings = [];
    for (let i = 0; i < 3; i++) {
      const rm = new THREE.Mesh(
        new THREE.RingGeometry(14.55 + i * 1.35, 14.78 + i * 1.35, 72),
        new THREE.MeshBasicMaterial({ color: 0xdef7f2, transparent: true, opacity: 0.34 - i * 0.08, side: THREE.DoubleSide })
      );
      rm.rotation.x = -Math.PI / 2;
      rm.position.y = -0.73;
      scene.add(rm);
      rippleRings.push(rm);
    }

    // ===== Multi-Layered Floating Jade Island =====
    const islandGroup = new THREE.Group();
    scene.add(islandGroup);

    // Sculpted layered stone & earth cliff base under the meadow
    const cliffUpper = new THREE.Mesh(
      new THREE.CylinderGeometry(14.2, 13.3, 0.72, 48),
      new THREE.MeshStandardMaterial({ color: 0x7a6a58, roughness: 0.94, flatShading: true })
    );
    cliffUpper.position.y = -0.48;
    cliffUpper.receiveShadow = true;
    islandGroup.add(cliffUpper);

    const cliffLower = new THREE.Mesh(
      new THREE.CylinderGeometry(13.4, 11.4, 0.85, 42),
      new THREE.MeshStandardMaterial({ color: 0x5c726d, roughness: 0.92, flatShading: true })
    );
    cliffLower.position.y = -1.1;
    islandGroup.add(cliffLower);

    // Overhanging painterly meadow top
    const meadowTex = createMeadowTexture();
    const meadowMat = new THREE.MeshStandardMaterial({ map: meadowTex, color: 0xffffff, roughness: 0.92, metalness: 0.02 });
    const groundMesh = new THREE.Mesh(new THREE.CylinderGeometry(14.35, 14.55, 0.28, 56), meadowMat);
    groundMesh.position.y = -0.14;
    groundMesh.receiveShadow = true;
    islandGroup.add(groundMesh);

    // Soft sculpted grass hills around perimeter seamlessly matched to meadow emerald
    const hillMat1 = new THREE.MeshStandardMaterial({ color: 0x458064, roughness: 0.94 });
    const hillMat2 = new THREE.MeshStandardMaterial({ color: 0x3b7359, roughness: 0.94 });
    [
      [-11.2, -0.3, 3.0, 0.68, hillMat1], [11.2, 1.3, 2.9, 0.65, hillMat1],
      [-3.8, -11.5, 3.3, 0.78, hillMat2], [4.2, -11.3, 3.1, 0.74, hillMat2],
      [-10.4, 8.6, 2.8, 0.62, hillMat2], [10.4, 8.2, 2.7, 0.60, hillMat1],
      [0.2, 11.6, 3.2, 0.56, hillMat1]
    ].forEach(h => {
      const m = new THREE.Mesh(new THREE.SphereGeometry(h[2], 20, 14), h[4]);
      m.scale.set(1, h[3] / h[2], 1);
      m.position.set(h[0], -0.08, h[1]);
      m.receiveShadow = true;
      islandGroup.add(m);
    });

    // Central Carved Stone Courtyard (看山石坪)
    const plazaTex = createPlazaTexture();
    const plazaMat = new THREE.MeshStandardMaterial({ map: plazaTex, color: 0xffffff, roughness: 0.85 });
    const plaza = new THREE.Mesh(new THREE.CylinderGeometry(3.15, 3.32, 0.14, 48), plazaMat);
    plaza.position.y = 0.03;
    plaza.receiveShadow = true;
    islandGroup.add(plaza);

    // Low carved stone curbing around central courtyard
    const curb = new THREE.Mesh(
      new THREE.TorusGeometry(3.15, 0.09, 8, 48),
      new THREE.MeshStandardMaterial({ color: 0xd6cdb8, roughness: 0.9 })
    );
    curb.rotation.x = Math.PI / 2;
    curb.position.y = 0.09;
    islandGroup.add(curb);

    // Curved Flagstone Pathways radiating cleanly to each station
    const stoneMat = new THREE.MeshStandardMaterial({ color: 0xebe3d0, roughness: 0.9 });
    STATIONS.forEach(st => {
      const steps = 6;
      for (let i = 1; i <= steps; i++) {
        const t = i / (steps + 1);
        const curve = Math.sin(t * Math.PI) * (st.idx % 2 === 0 ? 0.42 : -0.42);
        const sx = st.entryX * t + curve;
        const sz = st.entryZ * t;
        const r = 0.36 + (i % 2) * 0.08;
        const stone = new THREE.Mesh(new THREE.CylinderGeometry(r, r * 1.08, 0.08, 12), stoneMat);
        stone.position.set(sx, 0.03, sz);
        stone.rotation.y = i * 0.85;
        stone.receiveShadow = true;
        islandGroup.add(stone);
      }
    });

    // ===== 千里江山图 Distant Celadon-Lapis Peaks + Song Peach Blossoms + Stone Lanterns + Lotus + Drifting Petals =====
    const peakMatFar = new THREE.MeshStandardMaterial({ color: 0x3b7c79, roughness: 0.92, flatShading: true });
    const peakMatLapis = new THREE.MeshStandardMaterial({ color: 0x2a5f66, roughness: 0.9, flatShading: true });
    const peakCapGold = new THREE.MeshStandardMaterial({ color: 0xd8c393, roughness: 0.88, flatShading: true });
    [
      [-23, -16, 4.4, 7.6, peakMatLapis], [-14, -22, 3.8, 6.4, peakMatFar], [0, -25, 5.2, 8.8, peakMatLapis],
      [15, -21, 4.1, 7.0, peakMatFar], [24, -14, 4.5, 7.2, peakMatLapis], [26, 2, 3.6, 5.4, peakMatFar],
      [22, 16, 3.9, 6.1, peakMatLapis], [-25, 4, 3.8, 5.8, peakMatFar], [-22, 16, 4.0, 6.2, peakMatLapis]
    ].forEach(([px, pz, pr, ph, pm], idx) => {
      const pg = new THREE.Group();
      pg.position.set(px, -0.82, pz);
      const mainPeak = new THREE.Mesh(new THREE.ConeGeometry(pr, ph, 7), pm);
      mainPeak.position.y = ph * 0.5;
      mainPeak.rotation.y = idx * 0.7;
      pg.add(mainPeak);
      const subPeak = new THREE.Mesh(new THREE.ConeGeometry(pr * 0.62, ph * 0.62, 6), idx % 2 === 0 ? peakMatFar : peakMatLapis);
      subPeak.position.set(pr * 0.45, ph * 0.31, pr * 0.25);
      pg.add(subPeak);
      const ridgeCap = new THREE.Mesh(new THREE.ConeGeometry(pr * 0.32, ph * 0.26, 7), peakCapGold);
      ridgeCap.position.y = ph * 0.87;
      ridgeCap.rotation.y = idx * 0.7;
      pg.add(ridgeCap);
      scene.add(pg);
    });

    // Graceful Song Peach-Blossom Trees (桃花树)
    const peachTrunkMat = new THREE.MeshStandardMaterial({ color: 0x6f4e3c, roughness: 0.92 });
    const blossomMat1 = new THREE.MeshStandardMaterial({ color: 0xf4a9b2, roughness: 0.82 });
    const blossomMat2 = new THREE.MeshStandardMaterial({ color: 0xfbd3d7, roughness: 0.80 });
    [[-10.6, -1.2, 1.05], [10.6, 0.8, 0.98], [-8.8, 8.8, 0.92], [9.6, -8.2, 0.95], [1.2, 10.6, 0.96]].forEach(([tx, tz, scT]) => {
      const tg = new THREE.Group();
      tg.position.set(tx, 0, tz);
      tg.scale.setScalar(scT);
      const tr = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.18, 1.85, 8), peachTrunkMat);
      tr.position.y = 0.92;
      tr.rotation.z = 0.12;
      tr.castShadow = true;
      tg.add(tr);
      [[0.15, 2.05, 0, 0.92, blossomMat1], [-0.42, 1.88, 0.35, 0.66, blossomMat2], [0.58, 1.82, -0.22, 0.62, blossomMat2], [0.05, 2.38, -0.18, 0.65, blossomMat1]].forEach(([bx, by, bz, br, bm]) => {
        const puff = new THREE.Mesh(new THREE.DodecahedronGeometry(br, 1), bm);
        puff.position.set(bx, by, bz);
        puff.scale.y = 0.76;
        puff.castShadow = true;
        tg.add(puff);
      });
      islandGroup.add(tg);
    });

    // Warm Glowing Song Stone Garden Lanterns (石灯笼) along paths
    const lanternStoneMat = new THREE.MeshStandardMaterial({ color: 0xd8d0be, roughness: 0.88 });
    const stoneLanternGlowMat = new THREE.MeshBasicMaterial({ color: 0xffe29c });
    [[-3.7, -1.5], [-0.9, -3.9], [1.2, -3.8], [3.8, -1.5], [-3.2, 2.4], [3.2, 2.4]].forEach(([lx, lz]) => {
      const lg = new THREE.Group();
      lg.position.set(lx, 0.04, lz);
      const base = new THREE.Mesh(new THREE.CylinderGeometry(0.16, 0.22, 0.14, 6), lanternStoneMat);
      base.position.y = 0.07;
      lg.add(base);
      const col = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.10, 0.56, 6), lanternStoneMat);
      col.position.y = 0.42;
      col.castShadow = true;
      lg.add(col);
      const fire = new THREE.Mesh(new THREE.OctahedronGeometry(0.13, 0), stoneLanternGlowMat);
      fire.position.y = 0.78;
      lg.add(fire);
      const cap = new THREE.Mesh(new THREE.ConeGeometry(0.28, 0.22, 6), lanternStoneMat);
      cap.position.y = 0.98;
      cap.castShadow = true;
      lg.add(cap);
      islandGroup.add(lg);
    });

    // Floating Pink Lotus Blossoms (荷花) on the lake
    const lotusLeafMat = new THREE.MeshStandardMaterial({ color: 0x3f8465, roughness: 0.78 });
    const lotusPetalMat = new THREE.MeshStandardMaterial({ color: 0xf7b2bd, roughness: 0.65, emissive: 0x542228, emissiveIntensity: 0.12 });
    [[-16.2, 5.2], [-15.4, 6.4], [16.5, 4.8], [15.8, -6.5], [-6.2, 16.2], [7.4, 15.8]].forEach(([wx, wz], idx) => {
      const lg = new THREE.Group();
      lg.position.set(wx, -0.74, wz);
      const pad = new THREE.Mesh(new THREE.CylinderGeometry(0.55 + (idx % 2) * 0.14, 0.55, 0.04, 14), lotusLeafMat);
      lg.add(pad);
      if (idx % 2 === 0) {
        const flower = new THREE.Mesh(new THREE.ConeGeometry(0.22, 0.26, 7), lotusPetalMat);
        flower.rotation.x = Math.PI;
        flower.position.y = 0.14;
        lg.add(flower);
      }
      scene.add(lg);
    });

    // Gently Drifting Peach-Blossom Petals (落花粒子)
    const petalCount = isMobileInit ? 22 : 42;
    const petalPos = new Float32Array(petalCount * 3);
    const petalSeed = [];
    for (let i = 0; i < petalCount; i++) {
      const a = Math.random() * Math.PI * 2;
      const r = 2 + Math.random() * 12;
      petalPos[i * 3] = Math.cos(a) * r;
      petalPos[i * 3 + 1] = 1.2 + Math.random() * 5.2;
      petalPos[i * 3 + 2] = Math.sin(a) * r;
      petalSeed.push({ vx: 0.22 + Math.random() * 0.25, vy: 0.28 + Math.random() * 0.22, ph: Math.random() * 6.28 });
    }
    const petalGeo = new THREE.BufferGeometry();
    petalGeo.setAttribute("position", new THREE.BufferAttribute(petalPos, 3));
    const petalMat = new THREE.PointsMaterial({ color: 0xffc6cf, size: 0.28, transparent: true, opacity: 0.85, depthWrite: false });
    scene.add(new THREE.Points(petalGeo, petalMat));

    // ===== Night-Reactive Lantern Materials & Point Lights =====
    const lanternGlowMats = [];
    const nightPointLights = [];
    function makeLanternMat(hex) {
      const m = new THREE.MeshStandardMaterial({
        color: hex,
        emissive: new THREE.Color(hex),
        emissiveIntensity: 0.65,
        roughness: 0.3
      });
      lanternGlowMats.push(m);
      return m;
    }
    function addStationLight(parent, x, y, z, hex, dist) {
      const pl = new THREE.PointLight(hex, 0.28, dist || 14, 1.5);
      pl.position.set(x, y, z);
      parent.add(pl);
      nightPointLights.push(pl);
      return pl;
    }

    // ===== Miniature Garden Stone Lanterns (庭院石灯笼) =====
    const stoneLanternMat = new THREE.MeshStandardMaterial({ color: 0xd5cebf, roughness: 0.9 });
    function addGardenLantern(x, z) {
      const g = new THREE.Group();
      const post = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.13, 0.72, 6), stoneLanternMat);
      post.position.y = 0.36;
      post.castShadow = true;
      g.add(post);
      const glow = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.14, 0.24, 6), makeLanternMat(0xffcf73));
      glow.position.y = 0.82;
      g.add(glow);
      const cap = new THREE.Mesh(new THREE.ConeGeometry(0.28, 0.2, 6), stoneLanternMat);
      cap.position.y = 1.03;
      cap.castShadow = true;
      g.add(cap);
      g.position.set(x, 0, z);
      scene.add(g);
    }
    [[-3.6, -1.3], [3.6, -1.3], [-2.8, 2.7], [2.8, 2.7], [0, -3.7]].forEach(p => addGardenLantern(p[0], p[1]));

    // ===== Scenic Satellite Islets, Curved Red Arch Bridge, Lotus Cove & Moored Sampan Boat =====
    // 1. South-West Satellite Pine Islet connected by a miniature curved wooden bridge!
    const isletSW = new THREE.Group();
    const isoRock = new THREE.Mesh(new THREE.CylinderGeometry(2.6, 2.0, 1.1, 14), new THREE.MeshStandardMaterial({ color: 0x677c75, flatShading: true, roughness: 0.92 }));
    isoRock.position.y = -0.62;
    isletSW.add(isoRock);
    const isoTop = new THREE.Mesh(new THREE.CylinderGeometry(2.55, 2.65, 0.24, 16), hillMat1);
    isoTop.position.y = -0.08;
    isoTop.receiveShadow = true;
    isletSW.add(isoTop);
    isletSW.position.set(-14.6, 0, 10.6);
    scene.add(isletSW);
    addGardenLantern(-13.8, 9.7);

    // Curved Red-Lacquer Wooden Footbridge spanning water to SW islet
    const bridge = new THREE.Group();
    const brWood = new THREE.MeshStandardMaterial({ color: 0x9c6543, roughness: 0.84 });
    const brRail = new THREE.MeshStandardMaterial({ color: 0xc24d3b, roughness: 0.65 });
    for (let i = -3; i <= 3; i++) {
      const t = i / 3;
      const plank = new THREE.Mesh(new THREE.BoxGeometry(1.15, 0.1, 0.42), brWood);
      plank.position.set(0, Math.cos(t * 1.1) * 0.55 - 0.12, i * 0.46);
      plank.rotation.x = -Math.sin(t * 1.1) * 0.22;
      plank.castShadow = true;
      bridge.add(plank);
    }
    [-0.56, 0.56].forEach(rx => {
      const railArc = new THREE.Mesh(new THREE.TorusGeometry(2.2, 0.055, 8, 20, 1.25), brRail);
      railArc.rotation.y = Math.PI / 2;
      railArc.rotation.z = Math.PI / 2 - 0.625;
      railArc.position.set(rx, -1.22, 0);
      bridge.add(railArc);
    });
    bridge.position.set(-11.9, 0, 8.8);
    bridge.rotation.y = 0.68;
    scene.add(bridge);

    // 2. East & North-West Rocky Pine Islets
    [[16.4, -8.8, 2.2], [-16.8, -7.2, 2.4], [15.8, 9.4, 2.1]].forEach(ir => {
      const g = new THREE.Group();
      const b = new THREE.Mesh(new THREE.DodecahedronGeometry(ir[2], 0), new THREE.MeshStandardMaterial({ color: 0x627c77, flatShading: true, roughness: 0.92 }));
      b.scale.set(1.25, 0.58, 1.05);
      b.position.y = -0.35;
      g.add(b);
      g.position.set(ir[0], 0, ir[1]);
      scene.add(g);
    });

    // 3. Floating Lotus Pads & Blossoms in Calm Cove (South-East & North-East)
    const padMat = new THREE.MeshStandardMaterial({ color: 0x458b66, roughness: 0.78, side: THREE.DoubleSide });
    const lotusMat = new THREE.MeshStandardMaterial({ color: 0xfbe0e4, emissive: 0x5c2b35, emissiveIntensity: 0.12, roughness: 0.5 });
    [
      [11.8, 11.4, 0.62, true], [13.2, 10.6, 0.48, false], [10.8, 12.6, 0.52, true],
      [14.2, 6.2, 0.55, false], [15.4, 5.1, 0.65, true], [-9.2, 13.8, 0.58, true],
      [-7.8, 14.5, 0.45, false], [12.4, -11.8, 0.56, true]
    ].forEach(lp => {
      const pad = new THREE.Mesh(new THREE.CircleGeometry(lp[2], 14, 0.25, Math.PI * 1.82), padMat);
      pad.rotation.x = -Math.PI / 2;
      pad.rotation.z = Math.random() * Math.PI * 2;
      pad.position.set(lp[0], -0.71, lp[1]);
      scene.add(pad);
      if (lp[3]) {
        const fl = new THREE.Mesh(new THREE.OctahedronGeometry(0.18, 0), lotusMat);
        fl.scale.set(1.1, 0.72, 1.1);
        fl.position.set(lp[0], -0.60, lp[1]);
        scene.add(fl);
      }
    });

    // 4. Miniature Moored Wooden Sampan Boat (一叶轻舟) with warm bow lantern
    const boat = new THREE.Group();
    const hull = new THREE.Mesh(new THREE.CylinderGeometry(0.32, 0.56, 2.3, 8), new THREE.MeshStandardMaterial({ color: 0x7b5239, roughness: 0.85 }));
    hull.rotation.z = Math.PI / 2;
    hull.scale.set(0.58, 1.0, 1.1);
    hull.position.y = 0.05;
    hull.castShadow = true;
    boat.add(hull);
    const canopy = new THREE.Mesh(new THREE.CylinderGeometry(0.46, 0.46, 0.95, 12, 1, false, 0, Math.PI), new THREE.MeshStandardMaterial({ color: 0xd5c49c, roughness: 0.88, side: THREE.DoubleSide }));
    canopy.rotation.z = Math.PI / 2;
    canopy.position.set(-0.08, 0.28, 0);
    boat.add(canopy);
    const bowLantern = new THREE.Mesh(new THREE.SphereGeometry(0.13, 10, 8), makeLanternMat(0xffbe5c));
    bowLantern.position.set(1.05, 0.42, 0);
    boat.add(bowLantern);
    boat.position.set(11.6, -0.64, 13.0);
    boat.rotation.y = -0.62;
    scene.add(boat);

    // 5. Graceful Swimming Koi Fish beneath the emerald lake near lotus coves!
    const koiList = [];
    const koiBodyMat1 = new THREE.MeshStandardMaterial({ color: 0xe86b42, emissive: 0x5c2210, emissiveIntensity: 0.22, roughness: 0.35 });
    const koiBodyMat2 = new THREE.MeshStandardMaterial({ color: 0xf7e7cf, emissive: 0x4a3e28, emissiveIntensity: 0.16, roughness: 0.35 });
    [
      { cx: 12.8, cz: 9.2, rx: 2.3, rz: 1.8, sp: 0.48, ph: 0, mat: koiBodyMat1 },
      { cx: 12.8, cz: 9.2, rx: 1.7, rz: 2.2, sp: 0.42, ph: 3.1, mat: koiBodyMat2 },
      { cx: -8.6, cz: 13.6, rx: 2.0, rz: 1.4, sp: 0.52, ph: 1.4, mat: koiBodyMat1 }
    ].forEach(cfg => {
      const kg = new THREE.Group();
      const body = new THREE.Mesh(new THREE.SphereGeometry(0.22, 10, 8), cfg.mat);
      body.scale.set(0.55, 0.45, 1.55);
      kg.add(body);
      const tailFin = new THREE.Mesh(new THREE.ConeGeometry(0.14, 0.34, 4), cfg.mat);
      tailFin.rotation.x = Math.PI / 2;
      tailFin.scale.set(0.45, 1, 1);
      tailFin.position.z = -0.36;
      kg.add(tailFin);
      kg.position.set(cfg.cx, -0.71, cfg.cz);
      scene.add(kg);
      koiList.push({ g: kg, tail: tailFin, cfg });
    });

    // ===== Distant Layered Song-Dynasty Mountains (千里江山叠嶂) =====
    const mtnPalette = [0x4c8582, 0x3b7172, 0x5c9690, 0x2f6064, 0x6ca49c];
    const mtnSpecs = [
      [-34, -26, 12, 15], [-16, -34, 14, 19], [2, -36, 15, 21], [20, -32, 13, 18], [35, -22, 11, 14],
      [38, -2, 11, 13], [-38, -4, 12, 14], [30, 22, 10, 11], [-32, 20, 11, 12]
    ];
    mtnSpecs.forEach((m, i) => {
      const peak = new THREE.Mesh(
        new THREE.ConeGeometry(m[2], m[3], 6),
        new THREE.MeshStandardMaterial({ color: mtnPalette[i % mtnPalette.length], roughness: 0.92, flatShading: true })
      );
      peak.position.set(m[0], m[3] * 0.42 - 2.0, m[1]);
      peak.rotation.y = i * 1.15;
      scene.add(peak);
    });

    // ===== Rich Lush Pines, Flowering Trees & Mossy Rocks =====
    const trees = [];
    const trunkMat = new THREE.MeshStandardMaterial({ color: 0x664532, roughness: 0.95 });
    const leafMats = [
      new THREE.MeshStandardMaterial({ color: 0x255b4e, roughness: 0.84, flatShading: true }),
      new THREE.MeshStandardMaterial({ color: 0x347360, roughness: 0.84, flatShading: true }),
      new THREE.MeshStandardMaterial({ color: 0x4c8d72, roughness: 0.84, flatShading: true })
    ];
    const blossomMat = new THREE.MeshStandardMaterial({ color: 0xf4a8a3, roughness: 0.84, flatShading: true });

    function addPine(x, z, scVal) {
      const g = new THREE.Group();
      const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.18, 0.95, 7), trunkMat);
      trunk.position.y = 0.48;
      trunk.castShadow = true;
      g.add(trunk);
      for (let k = 0; k < 3; k++) {
        const cone = new THREE.Mesh(new THREE.ConeGeometry(0.84 - k * 0.18, 1.12 - k * 0.14, 7), leafMats[k]);
        cone.position.y = 1.1 + k * 0.6;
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

    function addBlossomTree(x, z, scVal) {
      const g = new THREE.Group();
      const tr = new THREE.Mesh(new THREE.CylinderGeometry(0.1, 0.16, 1.15, 7), trunkMat);
      tr.position.y = 0.58;
      tr.castShadow = true;
      g.add(tr);
      [[0, 1.55, 0, 0.72], [-0.45, 1.35, 0.25, 0.52], [0.46, 1.38, -0.18, 0.5]].forEach(p => {
        const cf = new THREE.Mesh(new THREE.IcosahedronGeometry(p[3], 1), blossomMat);
        cf.position.set(p[0], p[1], p[2]);
        cf.castShadow = true;
        g.add(cf);
      });
      g.position.set(x, 0, z);
      g.scale.setScalar(scVal);
      g.userData.phase = Math.random() * Math.PI * 2;
      scene.add(g);
      trees.push(g);
    }

    [
      [-11.8, -4.8, 1.18], [-10.5, -8.2, 0.95], [-5.2, -10.8, 1.22], [5.0, -10.7, 1.15],
      [11.0, -7.6, 1.05], [12.1, -0.3, 1.24], [11.2, 4.1, 0.96], [10.4, 8.2, 1.12],
      [2.2, 11.4, 1.08], [-2.8, 11.5, 0.92], [-11.8, 2.1, 1.1], [-11.4, -1.4, 0.88],
      [-15.2, 11.2, 1.15], [16.5, -8.5, 1.05], [-16.6, -7.0, 1.1], [15.8, 9.3, 1.02]
    ].forEach(c => addPine(c[0], c[1], c[2]));

    // Warm apricot/cherry blossom accent trees for color harmony!
    [[-10.2, 8.2, 0.95], [10.6, -2.2, 0.88], [-3.8, -11.4, 0.86], [0.2, 11.7, 0.9]].forEach(b => addBlossomTree(b[0], b[1], b[2]));

    // Mossy boulders
    const rockMat = new THREE.MeshStandardMaterial({ color: 0x839690, roughness: 0.92, flatShading: true });
    [[-10.4, 0.4, 0.65], [10.5, -0.8, 0.56], [-3.0, -10.2, 0.58], [3.8, 10.4, 0.62], [-14.0, 11.5, 0.6]].forEach(r => {
      const m = new THREE.Mesh(new THREE.DodecahedronGeometry(r[2], 0), rockMat);
      m.scale.set(1.22, 0.7, 1.0);
      m.position.set(r[0], r[2] * 0.25, r[1]);
      m.castShadow = true;
      scene.add(m);
    });

    // Drifting sunlit clouds & floating golden-blossom fireflies
    const clouds = [];
    const cloudMat = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 0.96, transparent: true, opacity: 0.82 });
    [[-22, 14, -22, 1.3], [18, 16, -25, 1.5], [26, 12, 5, 1.1], [-24, 13, 8, 1.2]].forEach(c => {
      const cg = new THREE.Group();
      [[0, 0, 0, 1.65], [1.45, -0.2, 0.3, 1.2], [-1.35, -0.15, -0.2, 1.25]].forEach(p => {
        const s = new THREE.Mesh(new THREE.SphereGeometry(p[3], 10, 8), cloudMat);
        s.scale.set(1.35, 0.54, 0.9);
        s.position.set(p[0], p[1], p[2]);
        cg.add(s);
      });
      cg.position.set(c[0], c[1], c[2]);
      cg.scale.setScalar(c[3]);
      cg.userData.baseX = c[0];
      cg.userData.speed = 0.2 + Math.random() * 0.16;
      scene.add(cg);
      clouds.push(cg);
    });

    const moteCount = 54;
    const motePos = new Float32Array(moteCount * 3);
    const moteSeed = [];
    for (let i = 0; i < moteCount; i++) {
      const ang = Math.random() * Math.PI * 2;
      const rad = 1.8 + Math.random() * 13.0;
      motePos[i * 3] = Math.cos(ang) * rad;
      motePos[i * 3 + 1] = 0.7 + Math.random() * 4.5;
      motePos[i * 3 + 2] = Math.sin(ang) * rad;
      moteSeed.push({ y0: motePos[i * 3 + 1], sp: 0.4 + Math.random() * 0.7 });
    }
    const moteGeo = new THREE.BufferGeometry();
    moteGeo.setAttribute("position", new THREE.BufferAttribute(motePos, 3));
    const moteMat = new THREE.PointsMaterial({
      color: 0xffe69c,
      map: glowSpriteTex,
      size: 0.72,
      transparent: true,
      opacity: 0.52,
      depthWrite: false,
      blending: THREE.AdditiveBlending
    });
    scene.add(new THREE.Points(moteGeo, moteMat));

    // Luminous Curved Path-Guide Dots (dissolve gracefully as Liu Kanshan walks!)
    const pathDotCount = 8;
    const pathDots = [];
    const pathDotGeo = new THREE.SphereGeometry(0.11, 8, 6);
    for (let i = 0; i < pathDotCount; i++) {
      const dm = new THREE.Mesh(pathDotGeo, new THREE.MeshBasicMaterial({ color: 0xffe49c, transparent: true, opacity: 0 }));
      dm.position.y = 0.14;
      scene.add(dm);
      pathDots.push(dm);
    }

    // ===== Handcrafted Architectural Landmarks (5 Distinct Miniature Gems) =====
    const clickableMeshes = [];
    const stationObjects = [];
    const animRefs = { astrolabeRings: [], ideaOrbs: [], smokePuffs: [], lanterns: [], bamboo: [] };

    const jadeRoofTex = createRoofTexture("#255f5c", "#1b4946");
    const cottageRoofTex = createRoofTexture("#376b60", "#275148");

    function registerClickable(obj, stationIdx) {
      obj.traverse(ch => {
        if (ch.isMesh) { ch.userData.stationIdx = stationIdx; clickableMeshes.push(ch); }
      });
    }

    STATIONS.forEach(st => {
      const root = new THREE.Group();
      root.position.set(st.x, 0, st.z);
      root.rotation.y = st.idx === 3 ? 0.56 : (st.idx === 0 ? 0.35 : Math.atan2(-st.x, -st.z));
      scene.add(root);

      // Two-step carved stone terrace foundation
      const base1 = new THREE.Mesh(
        new THREE.CylinderGeometry(2.35, 2.55, 0.24, 28),
        new THREE.MeshStandardMaterial({ color: 0xe9e1ce, roughness: 0.88 })
      );
      base1.position.y = 0.12;
      base1.receiveShadow = true;
      base1.castShadow = true;
      root.add(base1);

      const base2 = new THREE.Mesh(
        new THREE.CylinderGeometry(1.98, 2.12, 0.18, 28),
        new THREE.MeshStandardMaterial({ color: 0xf4eee0, roughness: 0.86 })
      );
      base2.position.y = 0.31;
      base2.receiveShadow = true;
      root.add(base2);

      if (st.idx === 0) {
        // 0 · 围读 · 青绿书阁 (Double-Tier Song Editorial Pavilion)
        const pillarMat = new THREE.MeshStandardMaterial({ color: 0xb94c3c, roughness: 0.65 });
        const roofMat = new THREE.MeshStandardMaterial({ map: jadeRoofTex, roughness: 0.52 });
        const goldMat = new THREE.MeshStandardMaterial({ color: 0xdfb65c, metalness: 0.5, roughness: 0.3 });

        // Warm glowing lattice shoji inner core
        const coreRoom = new THREE.Mesh(new THREE.CylinderGeometry(1.08, 1.08, 1.55, 8), makeLanternMat(0xffe1a0));
        coreRoom.position.y = 1.18;
        root.add(coreRoom);
        // Dark timber corner ribs + 6 cinnabar outer pillars
        for (let k = 0; k < 6; k++) {
          const a = (k / 6) * Math.PI * 2;
          const pil = new THREE.Mesh(new THREE.CylinderGeometry(0.095, 0.11, 2.15, 10), pillarMat);
          pil.position.set(Math.cos(a) * 1.48, 1.45, Math.sin(a) * 1.48);
          pil.castShadow = true;
          root.add(pil);
          // Hanging tiny cinnabar eave lanterns on alternate pillars
          if (k % 2 === 0) {
            const hl = new THREE.Mesh(new THREE.SphereGeometry(0.15, 10, 8), makeLanternMat(0xffae52));
            hl.scale.set(0.88, 1.25, 0.88);
            hl.position.set(Math.cos(a) * 1.82, 2.18, Math.sin(a) * 1.82);
            root.add(hl);
            animRefs.lanterns.push(hl);
          }
        }
        // Double-tier sweeping glazed pagoda roofs + golden spire finial
        const roof1 = new THREE.Mesh(new THREE.ConeGeometry(2.65, 0.95, 6), roofMat);
        roof1.position.y = 2.86;
        roof1.castShadow = true;
        root.add(roof1);
        const trim1 = new THREE.Mesh(new THREE.TorusGeometry(2.45, 0.055, 6, 6), goldMat);
        trim1.rotation.x = Math.PI / 2;
        trim1.position.y = 2.42;
        root.add(trim1);

        const upperWall = new THREE.Mesh(new THREE.CylinderGeometry(0.92, 0.98, 0.62, 6), new THREE.MeshStandardMaterial({ color: 0xf7f1e2, roughness: 0.8 }));
        upperWall.position.y = 3.38;
        root.add(upperWall);
        const roof2 = new THREE.Mesh(new THREE.ConeGeometry(1.68, 0.86, 6), roofMat);
        roof2.position.y = 3.98;
        roof2.castShadow = true;
        root.add(roof2);
        const finial = new THREE.Mesh(new THREE.SphereGeometry(0.2, 12, 10), goldMat);
        finial.position.y = 4.46;
        root.add(finial);
        // Outdoor reading scroll table in front
        const desk = new THREE.Mesh(new THREE.BoxGeometry(1.05, 0.45, 0.56), new THREE.MeshStandardMaterial({ color: 0x7a5138, roughness: 0.82 }));
        desk.position.set(0, 0.62, 1.52);
        desk.castShadow = true;
        root.add(desk);
        const scroll = new THREE.Mesh(new THREE.BoxGeometry(0.68, 0.04, 0.34), new THREE.MeshStandardMaterial({ color: 0xfef9eb }));
        scroll.position.set(0, 0.87, 1.52);
        root.add(scroll);
        addStationLight(root, 0, 2.2, 0.6, 0xffcd73, 15);
      } else if (st.idx === 1) {
        // 1 · 深夜圆桌 · 月下圆亭 (Moon-Gate Bamboo Tea Terrace)
        const woodMat = new THREE.MeshStandardMaterial({ color: 0x6d4732, roughness: 0.82 });
        const bambooMat = new THREE.MeshStandardMaterial({ color: 0x4b8f64, roughness: 0.65 });

        // Ornate circular Moon-Gate frame behind the tea table
        const gateRing = new THREE.Mesh(new THREE.TorusGeometry(1.92, 0.16, 12, 36, Math.PI * 1.15), woodMat);
        gateRing.rotation.z = -0.23;
        gateRing.position.set(0, 1.65, -0.95);
        gateRing.castShadow = true;
        root.add(gateRing);
        // Luminous Golden Full Moon floating cleanly inside upper arch
        const moon = new THREE.Mesh(new THREE.SphereGeometry(0.56, 20, 16), makeLanternMat(0xffe7a8));
        moon.scale.set(1, 1, 0.35);
        moon.position.set(0, 2.85, -1.0);
        root.add(moon);

        // Bamboo groves framing the moon-gate
        [[-1.85, -1.1, 2.7], [-1.55, -1.35, 3.1], [1.75, -1.15, 2.9], [1.48, -1.38, 2.4]].forEach(bm => {
          const stk = new THREE.Mesh(new THREE.CylinderGeometry(0.055, 0.068, bm[2], 7), bambooMat);
          stk.position.set(bm[0], 0.38 + bm[2] / 2, bm[1]);
          stk.userData.phase = bm[0];
          root.add(stk);
          animRefs.bamboo.push(stk);
        });

        // Round cedar tea table + glowing tea candle + celadon teapot + 4 plush cushions
        const tableTop = new THREE.Mesh(new THREE.CylinderGeometry(0.96, 0.96, 0.11, 24), woodMat);
        tableTop.position.set(0, 0.9, 0.25);
        tableTop.castShadow = true;
        root.add(tableTop);
        const tableLeg = new THREE.Mesh(new THREE.CylinderGeometry(0.24, 0.38, 0.52, 12), woodMat);
        tableLeg.position.set(0, 0.62, 0.25);
        root.add(tableLeg);
        const teapot = new THREE.Mesh(new THREE.SphereGeometry(0.2, 12, 10), new THREE.MeshStandardMaterial({ color: 0xc85a48, roughness: 0.42 }));
        teapot.scale.set(1.12, 0.85, 1.12);
        teapot.position.set(-0.18, 1.08, 0.22);
        root.add(teapot);
        const candle = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.09, 0.22, 10), makeLanternMat(0xffcf6e));
        candle.position.set(0.22, 1.06, 0.28);
        root.add(candle);

        const cushColors = [0x2e6460, 0xd16e43, 0x628c63, 0xd49c46];
        for (let k = 0; k < 4; k++) {
          const ang = (k / 4) * Math.PI * 2 + Math.PI / 4;
          const cush = new THREE.Mesh(new THREE.CylinderGeometry(0.34, 0.38, 0.18, 16), new THREE.MeshStandardMaterial({ color: cushColors[k], roughness: 0.88 }));
          cush.position.set(Math.cos(ang) * 1.44, 0.48, 0.25 + Math.sin(ang) * 1.44);
          cush.castShadow = true;
          root.add(cush);
        }
        // Two warm swaying paper lanterns suspended from the arch
        [-1.38, 1.38].forEach(lx => {
          const lmp = new THREE.Mesh(new THREE.SphereGeometry(0.25, 14, 10), makeLanternMat(0xffb454));
          lmp.scale.set(0.92, 1.22, 0.92);
          lmp.position.set(lx, 2.35, -0.72);
          root.add(lmp);
          animRefs.lanterns.push(lmp);
        });
        addStationLight(root, 0, 2.3, 0.2, 0xffba63, 16);
      } else if (st.idx === 2) {
        // 2 · Idea 开源社区 · 灵感共创树 (Golden-Emerald Inspiration Tree + Glowing Idea Orbs)
        const barkMat = new THREE.MeshStandardMaterial({ color: 0x664631, roughness: 0.94 });
        const mainTrunk = new THREE.Mesh(new THREE.CylinderGeometry(0.3, 0.52, 2.3, 10), barkMat);
        mainTrunk.position.y = 1.4;
        mainTrunk.castShadow = true;
        root.add(mainTrunk);
        // Sculpted forked branches
        [[0.62, 2.35, 0.18, -0.48], [-0.58, 2.25, -0.22, 0.5], [0.06, 2.45, 0.55, 0.36], [-0.1, 2.35, -0.52, -0.35]].forEach(b => {
          const br = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.2, 1.45, 8), barkMat);
          br.position.set(b[0], b[1], b[2]);
          br.rotation.z = b[3];
          br.castShadow = true;
          root.add(br);
        });
        // Multi-toned rich canopy (emerald + sunlit chartreuse + warm golden-blossom accents)
        const cMats = [
          new THREE.MeshStandardMaterial({ color: 0x3b7d64, roughness: 0.82, flatShading: true }),
          new THREE.MeshStandardMaterial({ color: 0x5ca06e, roughness: 0.82, flatShading: true }),
          new THREE.MeshStandardMaterial({ color: 0x8db86c, roughness: 0.82, flatShading: true }),
          new THREE.MeshStandardMaterial({ color: 0xecc46c, roughness: 0.80, flatShading: true })
        ];
        [
          [0, 3.55, 0, 1.28, cMats[0]], [-1.15, 2.95, -0.25, 0.92, cMats[1]],
          [1.12, 3.0, 0.25, 0.95, cMats[2]], [0.1, 3.05, 0.95, 0.86, cMats[1]],
          [-0.45, 3.45, 0.65, 0.68, cMats[3]], [0.65, 3.5, -0.55, 0.7, cMats[3]]
        ].forEach(c => {
          const cf = new THREE.Mesh(new THREE.IcosahedronGeometry(c[3], 1), c[4]);
          cf.scale.set(1.14, 0.78, 1.08);
          cf.position.set(c[0], c[1], c[2]);
          cf.castShadow = true;
          root.add(cf);
        });
        // 8 Radiant Crystal Idea Lanterns hanging & bobbing
        const orbHexes = [0xffcf5e, 0xff855c, 0x76e6cc, 0xffe488, 0x90e88d, 0xffad5c, 0x8be2ff, 0xff9ec2];
        for (let k = 0; k < 8; k++) {
          const ang = (k / 8) * Math.PI * 2;
          const orb = new THREE.Mesh(new THREE.OctahedronGeometry(0.24, 0), makeLanternMat(orbHexes[k]));
          orb.position.set(Math.cos(ang) * 1.62, 2.38 + (k % 2) * 0.5, Math.sin(ang) * 1.62);
          orb.userData.baseY = orb.position.y;
          orb.userData.phase = k * 0.95;
          root.add(orb);
          animRefs.ideaOrbs.push(orb);
        }
        // Illuminated Open-Source Kiosk Board beside roots
        const kPost = new THREE.Mesh(new THREE.BoxGeometry(1.15, 0.82, 0.1), new THREE.MeshStandardMaterial({ color: 0x6f4c35 }));
        kPost.position.set(1.28, 1.02, 0.98);
        kPost.rotation.y = -0.55;
        kPost.castShadow = true;
        root.add(kPost);
        const kFace = new THREE.Mesh(new THREE.PlaneGeometry(0.98, 0.66), makeLanternMat(0xfff1c9));
        kFace.position.set(1.24, 1.02, 1.03);
        kFace.rotation.y = -0.55;
        root.add(kFace);
        addStationLight(root, 0, 2.8, 0, 0x9ef5cf, 15);
      } else if (st.idx === 3) {
        // 3 · 桌宠与日记 · 看山小屋 (Storybook Half-Timbered Cottage + Flowerbox + Smoking Chimney)
        const wallMat = new THREE.MeshStandardMaterial({ color: 0xfaf3e3, roughness: 0.86 });
        const beamMat = new THREE.MeshStandardMaterial({ color: 0x6c4732, roughness: 0.85 });
        const roofMat = new THREE.MeshStandardMaterial({ map: cottageRoofTex, roughness: 0.62 });

        const house = new THREE.Mesh(new THREE.BoxGeometry(2.25, 1.6, 1.9), wallMat);
        house.position.set(0, 1.18, -0.1);
        house.castShadow = true;
        house.receiveShadow = true;
        root.add(house);
        // Half-timbered vertical & horizontal beams for charming detail
        [[-1.13, 0.86], [1.13, 0.86], [-1.13, -1.06], [1.13, -1.06]].forEach(b => {
          const bm = new THREE.Mesh(new THREE.BoxGeometry(0.12, 1.62, 0.12), beamMat);
          bm.position.set(b[0], 1.18, b[1]);
          root.add(bm);
        });
        // Overhanging pitched roof with warm ridge beam
        const roof = new THREE.Mesh(new THREE.ConeGeometry(2.22, 1.55, 4), roofMat);
        roof.position.set(0, 2.68, -0.1);
        roof.rotation.y = Math.PI / 4;
        roof.castShadow = true;
        root.add(roof);
        // Stone chimney + curled translucent smoke rings
        const chim = new THREE.Mesh(new THREE.BoxGeometry(0.38, 0.95, 0.38), new THREE.MeshStandardMaterial({ color: 0xbc614c, roughness: 0.85 }));
        chim.position.set(0.72, 2.88, -0.45);
        chim.castShadow = true;
        root.add(chim);
        const smokeMat = new THREE.MeshStandardMaterial({ color: 0xffffff, transparent: true, opacity: 0.55, roughness: 1 });
        for (let k = 0; k < 3; k++) {
          const puff = new THREE.Mesh(new THREE.SphereGeometry(0.2 + k * 0.06, 10, 8), smokeMat.clone());
          puff.position.set(0.72, 3.45 + k * 0.45, -0.45);
          puff.userData.phase = k / 3;
          root.add(puff);
          animRefs.smokePuffs.push(puff);
        }
        // Cozy wooden front door + brass knob + porch overhang
        const door = new THREE.Mesh(new THREE.BoxGeometry(0.58, 1.02, 0.1), beamMat);
        door.position.set(-0.42, 0.88, 0.86);
        root.add(door);
        const knob = new THREE.Mesh(new THREE.SphereGeometry(0.055, 8, 8), new THREE.MeshStandardMaterial({ color: 0xe3bd62, metalness: 0.6 }));
        knob.position.set(-0.22, 0.86, 0.93);
        root.add(knob);
        const porchLamp = new THREE.Mesh(new THREE.SphereGeometry(0.12, 10, 8), makeLanternMat(0xffc966));
        porchLamp.position.set(-0.42, 1.54, 0.98);
        root.add(porchLamp);

        // Warm glowing round bay window + cute colorful flowerbox
        const winFrame = new THREE.Mesh(new THREE.TorusGeometry(0.36, 0.05, 8, 20), beamMat);
        winFrame.position.set(0.48, 1.24, 0.87);
        root.add(winFrame);
        const win = new THREE.Mesh(new THREE.CircleGeometry(0.34, 18), makeLanternMat(0xffd268));
        win.position.set(0.48, 1.24, 0.86);
        root.add(win);
        const fbox = new THREE.Mesh(new THREE.BoxGeometry(0.68, 0.16, 0.22), beamMat);
        fbox.position.set(0.48, 0.82, 0.96);
        root.add(fbox);
        [0xf58e8e, 0xffe078, 0xf7b2d9].forEach((fc, fi) => {
          const bl = new THREE.Mesh(new THREE.SphereGeometry(0.1, 8, 6), new THREE.MeshStandardMaterial({ color: fc }));
          bl.position.set(0.28 + fi * 0.2, 0.95, 0.96);
          root.add(bl);
        });
        // Side window too
        const winSide = new THREE.Mesh(new THREE.CircleGeometry(0.28, 16), makeLanternMat(0xffd268));
        winSide.rotation.y = Math.PI / 2;
        winSide.position.set(1.14, 1.22, -0.08);
        root.add(winSide);

        // Cute cinnabar diary mailbox beside cottage
        const mbPost = new THREE.Mesh(new THREE.CylinderGeometry(0.055, 0.055, 0.88, 8), beamMat);
        mbPost.position.set(1.48, 0.78, 0.78);
        root.add(mbPost);
        const mbBox = new THREE.Mesh(new THREE.BoxGeometry(0.44, 0.32, 0.34), new THREE.MeshStandardMaterial({ color: 0xc85a48, roughness: 0.55 }));
        mbBox.position.set(1.48, 1.26, 0.78);
        mbBox.castShadow = true;
        root.add(mbBox);
        addStationLight(root, 0.4, 1.4, 1.2, 0xffca68, 16);
      } else if (st.idx === 4) {
        // 4 · 模型分配师 · 星盘观星台 (Gilded Jade & Brass Celestial Observatory)
        const jadeAltar = new THREE.Mesh(
          new THREE.CylinderGeometry(1.52, 1.72, 0.36, 28),
          new THREE.MeshStandardMaterial({ color: 0x357470, roughness: 0.55 })
        );
        jadeAltar.position.y = 0.56;
        jadeAltar.castShadow = true;
        root.add(jadeAltar);
        const brassMat = new THREE.MeshStandardMaterial({ color: 0xdfb45a, metalness: 0.55, roughness: 0.28 });
        // 4 glowing brass corner obelisk bollards
        for (let k = 0; k < 4; k++) {
          const a = (k / 4) * Math.PI * 2 + Math.PI / 4;
          const ob = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.13, 0.85, 6), new THREE.MeshStandardMaterial({ color: 0xe6dfd0, roughness: 0.75 }));
          ob.position.set(Math.cos(a) * 1.75, 0.78, Math.sin(a) * 1.75);
          ob.castShadow = true;
          root.add(ob);
          const cap = new THREE.Mesh(new THREE.OctahedronGeometry(0.11, 0), makeLanternMat(0x7eeae0));
          cap.position.set(Math.cos(a) * 1.75, 1.28, Math.sin(a) * 1.75);
          root.add(cap);
        }
        const ped = new THREE.Mesh(new THREE.CylinderGeometry(0.38, 0.62, 0.95, 16), new THREE.MeshStandardMaterial({ color: 0x265956, roughness: 0.48 }));
        ped.position.y = 1.18;
        ped.castShadow = true;
        root.add(ped);
        // Luminous Celestial Core + 3 Rotating Armillary Rings with Orbiting Multi-Model Spheres
        const core = new THREE.Mesh(new THREE.OctahedronGeometry(0.42, 1), makeLanternMat(0x7bf0e2));
        core.position.y = 2.68;
        root.add(core);
        const ringConfigs = [
          { r: 1.42, mat: brassMat, rx: 0.45, ry: 0.2, sp: 0.45, orbHex: 0x6ef0d2 },
          { r: 1.08, mat: new THREE.MeshStandardMaterial({ color: 0x3b968e, metalness: 0.4, roughness: 0.35 }), rx: -0.65, ry: 0.8, sp: -0.68, orbHex: 0xff8462 },
          { r: 0.76, mat: new THREE.MeshStandardMaterial({ color: 0xd96852, metalness: 0.4, roughness: 0.35 }), rx: 1.1, ry: 0.1, sp: 0.92, orbHex: 0xffd564 }
        ];
        ringConfigs.forEach(rc => {
          const rg = new THREE.Group();
          rg.position.y = 2.68;
          rg.rotation.set(rc.rx, rc.ry, 0);
          rg.add(new THREE.Mesh(new THREE.TorusGeometry(rc.r, 0.052, 10, 44), rc.mat));
          const orb = new THREE.Mesh(new THREE.SphereGeometry(0.19, 16, 12), makeLanternMat(rc.orbHex));
          orb.position.set(rc.r, 0, 0);
          rg.add(orb);
          rg.userData.sp = rc.sp;
          root.add(rg);
          animRefs.astrolabeRings.push(rg);
        });
        addStationLight(root, 0, 2.7, 0, 0x7beee6, 16);
      } else if (st.idx === 5) {
        // 5 · 漂流信封 · 漂流渡口 (Waterside Song Post Pavilion + Floating Wax-Sealed Envelope & Drifting Bottle)
        const deckMat = new THREE.MeshStandardMaterial({ color: 0x8d6346, roughness: 0.78 });
        const deck = new THREE.Mesh(new THREE.BoxGeometry(2.8, 0.24, 2.2), deckMat);
        deck.position.y = 0.48;
        deck.castShadow = true;
        deck.receiveShadow = true;
        root.add(deck);

        // Two vermilion Song-Dynasty pavilion posts + curved celadon eave
        const pillarMat = new THREE.MeshStandardMaterial({ color: 0xa63d33, roughness: 0.52 });
        [-1.02, 1.02].forEach(px => {
          const post = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.10, 2.25, 12), pillarMat);
          post.position.set(px, 1.66, -0.42);
          post.castShadow = true;
          root.add(post);
        });
        const beam = new THREE.Mesh(new THREE.BoxGeometry(2.55, 0.16, 0.22), pillarMat);
        beam.position.set(0, 2.74, -0.42);
        beam.castShadow = true;
        root.add(beam);

        const eaveRoof = new THREE.Mesh(
          new THREE.CylinderGeometry(0.32, 1.85, 0.72, 4),
          new THREE.MeshStandardMaterial({ map: createRoofTexture("#2c6862", "#1e4b47"), roughness: 0.45 })
        );
        eaveRoof.rotation.y = Math.PI / 4;
        eaveRoof.scale.set(1.18, 1.0, 0.72);
        eaveRoof.position.set(0, 3.16, -0.42);
        eaveRoof.castShadow = true;
        root.add(eaveRoof);

        // Warm glowing lantern under the eave
        const lan = new THREE.Mesh(new THREE.SphereGeometry(0.18, 14, 10), makeLanternMat(0xffd28a));
        lan.position.set(-0.78, 2.42, -0.18);
        root.add(lan);

        // Cinnabar Song Letter Post Pillar
        const postBox = new THREE.Mesh(new THREE.BoxGeometry(0.56, 1.12, 0.44), new THREE.MeshStandardMaterial({ color: 0xb94a3e, roughness: 0.46 }));
        postBox.position.set(-0.62, 1.16, 0.42);
        postBox.castShadow = true;
        root.add(postBox);
        const postCap = new THREE.Mesh(new THREE.BoxGeometry(0.68, 0.12, 0.56), new THREE.MeshStandardMaterial({ color: 0x265956, roughness: 0.48 }));
        postCap.position.set(-0.62, 1.76, 0.42);
        root.add(postCap);
        const slot = new THREE.Mesh(new THREE.BoxGeometry(0.34, 0.05, 0.04), new THREE.MeshBasicMaterial({ color: 0x2b1815 }));
        slot.position.set(-0.62, 1.48, 0.65);
        root.add(slot);

        // Floating Luminous Drifting Bottle + Rice-Paper Wax-Sealed Envelope (gently rotates!)
        const floatGrp = new THREE.Group();
        floatGrp.position.set(0.46, 1.72, 0.35);
        const bottleBody = new THREE.Mesh(
          new THREE.CylinderGeometry(0.24, 0.28, 0.62, 16),
          new THREE.MeshStandardMaterial({ color: 0x8de0d6, transparent: true, opacity: 0.72, roughness: 0.18, metalness: 0.1 })
        );
        bottleBody.position.set(-0.34, -0.25, 0);
        bottleBody.rotation.z = 0.24;
        floatGrp.add(bottleBody);
        const cork = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.12, 0.18, 12), new THREE.MeshStandardMaterial({ color: 0xd4a46a, roughness: 0.85 }));
        cork.position.set(-0.44, 0.12, 0);
        cork.rotation.z = 0.24;
        floatGrp.add(cork);

        const envPaper = new THREE.Mesh(
          new THREE.BoxGeometry(0.86, 0.56, 0.06),
          new THREE.MeshStandardMaterial({ color: 0xfff8e7, roughness: 0.65, emissive: 0x442a16, emissiveIntensity: 0.18 })
        );
        envPaper.position.set(0.22, 0.14, 0.06);
        envPaper.rotation.set(-0.18, -0.25, 0.12);
        envPaper.castShadow = true;
        floatGrp.add(envPaper);

        const waxSeal = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.11, 0.075, 16), makeLanternMat(0xd94b3d));
        waxSeal.rotation.x = Math.PI / 2;
        waxSeal.position.set(0.22, 0.14, 0.09);
        floatGrp.add(waxSeal);

        floatGrp.userData.sp = 0.55;
        root.add(floatGrp);
        animRefs.astrolabeRings.push(floatGrp);
        addStationLight(root, 0.2, 2.2, 0.35, 0xffc688, 16);
      }

      registerClickable(root, st.idx);

      // Luminous Entrance Portal Ring
      const portalGroup = new THREE.Group();
      portalGroup.position.set(st.entryX, 0.06, st.entryZ);
      const ringOuter = new THREE.Mesh(
        new THREE.RingGeometry(0.88, 1.08, 36),
        new THREE.MeshBasicMaterial({ color: st.color, transparent: true, opacity: 0.65, side: THREE.DoubleSide })
      );
      ringOuter.rotation.x = -Math.PI / 2;
      portalGroup.add(ringOuter);
      const ringFill = new THREE.Mesh(
        new THREE.CircleGeometry(0.88, 32),
        new THREE.MeshBasicMaterial({ color: st.color, transparent: true, opacity: 0.16, side: THREE.DoubleSide })
      );
      ringFill.rotation.x = -Math.PI / 2;
      portalGroup.add(ringFill);
      const aura = new THREE.Mesh(
        new THREE.CylinderGeometry(0.96, 0.96, 0.95, 28, 1, true),
        new THREE.MeshBasicMaterial({ color: st.color, transparent: true, opacity: 0.11, side: THREE.DoubleSide, depthWrite: false })
      );
      aura.position.y = 0.48;
      portalGroup.add(aura);
      portalGroup.traverse(ch => { if (ch.isMesh) { ch.userData.stationIdx = st.idx; clickableMeshes.push(ch); } });
      scene.add(portalGroup);

      // Crisp Projected HTML Floating Label
      const lbl = document.createElement("button");
      lbl.type = "button";
      lbl.className = "k3d-label";
      lbl.innerHTML = `<span class="k3d-dot" style="background:${st.hex}"></span><span class="k3d-name">${st.name}</span><span class="k3d-place">${st.place}</span>`;
      lbl.addEventListener("click", ev => { ev.stopPropagation(); walkToStation(st.idx, true); });
      labelsHost.appendChild(lbl);

      stationObjects.push({
        st, root, portalGroup, ringOuter, ringFill, aura, lbl,
        labelAnchor: new THREE.Vector3(st.x, st.idx === 0 ? 5.15 : st.idx === 2 ? 4.8 : 4.45, st.z)
      });
    });

    // ===== Target Ground Click Ripple =====
    const targetRing = new THREE.Mesh(
      new THREE.RingGeometry(0.32, 0.52, 32),
      new THREE.MeshBasicMaterial({ color: 0xffe49c, transparent: true, opacity: 0, side: THREE.DoubleSide })
    );
    targetRing.rotation.x = -Math.PI / 2;
    targetRing.position.y = 0.08;
    scene.add(targetRing);

    // ===== Sculpted 3D Liu Kanshan (Scale 1.15 for Crystal Clarity in God's-Eye View!) =====
    const kanshan = new THREE.Group();
    const kanshanBodyGroup = new THREE.Group();
    kanshan.add(kanshanBodyGroup);

    const furMat = new THREE.MeshStandardMaterial({ color: 0xffffff, emissive: 0x2a3330, emissiveIntensity: 0.14, roughness: 0.48, metalness: 0.02 });
    const blackMat = new THREE.MeshStandardMaterial({ color: 0x16191b, roughness: 0.2, metalness: 0.08 });
    const limbMat = new THREE.MeshStandardMaterial({ color: 0x202426, roughness: 0.48 });
    const catchlightMat = new THREE.MeshBasicMaterial({ color: 0xffffff });

    const lathePts = [
      new THREE.Vector2(0.0, 0.0), new THREE.Vector2(0.36, 0.03), new THREE.Vector2(0.50, 0.20),
      new THREE.Vector2(0.54, 0.48), new THREE.Vector2(0.50, 0.86), new THREE.Vector2(0.45, 1.20),
      new THREE.Vector2(0.36, 1.40), new THREE.Vector2(0.20, 1.49), new THREE.Vector2(0.0, 1.51)
    ];
    const bodyMesh = new THREE.Mesh(new THREE.LatheGeometry(lathePts, 28), furMat);
    bodyMesh.position.y = 0.38;
    bodyMesh.scale.set(0.96, 1.0, 1.08);
    bodyMesh.castShadow = true;
    bodyMesh.receiveShadow = true;
    kanshanBodyGroup.add(bodyMesh);

    function makeEar(side) {
      const ear = new THREE.Mesh(new THREE.ConeGeometry(0.2, 0.56, 16), furMat);
      ear.scale.set(0.95, 1.0, 0.72);
      ear.position.set(side * 0.25, 1.96, -0.05);
      ear.rotation.z = -side * 0.14;
      ear.castShadow = true;
      return ear;
    }
    const earL = makeEar(-1), earR = makeEar(1);
    kanshanBodyGroup.add(earL, earR);

    const muzzle = new THREE.Mesh(new THREE.SphereGeometry(0.28, 18, 14), furMat);
    muzzle.scale.set(0.92, 0.78, 1.48);
    muzzle.position.set(0, 1.42, 0.43);
    muzzle.castShadow = true;
    kanshanBodyGroup.add(muzzle);

    const nose = new THREE.Mesh(new THREE.SphereGeometry(0.22, 20, 16), blackMat);
    nose.scale.set(0.96, 0.88, 1.18);
    nose.position.set(0, 1.46, 0.76);
    nose.castShadow = true;
    kanshanBodyGroup.add(nose);

    // Glossy eyes with lively white specular catchlights
    [-0.23, 0.23].forEach(ex => {
      const eye = new THREE.Mesh(new THREE.SphereGeometry(0.068, 12, 10), blackMat);
      eye.position.set(ex, 1.54, 0.43);
      kanshanBodyGroup.add(eye);
      const gl = new THREE.Mesh(new THREE.SphereGeometry(0.02, 8, 6), catchlightMat);
      gl.position.set(ex + (ex > 0 ? 0.022 : -0.012), 1.565, 0.485);
      kanshanBodyGroup.add(gl);
    });

    const tail = new THREE.Mesh(new THREE.SphereGeometry(0.25, 16, 12), furMat);
    tail.position.set(0, 0.68, -0.6);
    tail.castShadow = true;
    kanshanBodyGroup.add(tail);

    function makeArm(side) {
      const pivot = new THREE.Group();
      pivot.position.set(side * 0.48, 1.2, 0.04);
      const upper = new THREE.Mesh(new THREE.CylinderGeometry(0.072, 0.065, 0.58, 10), limbMat);
      upper.position.set(side * 0.05, -0.27, 0);
      upper.rotation.z = side * 0.14;
      upper.castShadow = true;
      pivot.add(upper);
      const hand = new THREE.Mesh(new THREE.SphereGeometry(0.092, 10, 8), limbMat);
      hand.position.set(side * 0.09, -0.56, 0.02);
      pivot.add(hand);
      return pivot;
    }
    const armL = makeArm(-1), armR = makeArm(1);
    kanshanBodyGroup.add(armL, armR);

    function makeLeg(side) {
      const pivot = new THREE.Group();
      pivot.position.set(side * 0.22, 0.44, 0);
      const shin = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.08, 0.36, 10), limbMat);
      shin.position.y = -0.18;
      shin.castShadow = true;
      pivot.add(shin);
      const foot = new THREE.Mesh(new THREE.SphereGeometry(0.115, 12, 10), limbMat);
      foot.scale.set(0.95, 0.65, 1.4);
      foot.position.set(0, -0.37, 0.05);
      foot.castShadow = true;
      pivot.add(foot);
      return pivot;
    }
    const legL = makeLeg(-1), legR = makeLeg(1);
    kanshanBodyGroup.add(legL, legR);

    // Grounded contact shadow + subtle jade locator halo so Liu Kanshan always stands out
    const contactShadow = new THREE.Mesh(
      new THREE.CircleGeometry(0.68, 24),
      new THREE.MeshBasicMaterial({ color: 0x16322d, transparent: true, opacity: 0.28 })
    );
    contactShadow.rotation.x = -Math.PI / 2;
    contactShadow.position.y = 0.07;
    kanshan.add(contactShadow);

    const footHalo = new THREE.Mesh(
      new THREE.RingGeometry(0.72, 0.86, 32),
      new THREE.MeshBasicMaterial({ color: 0xffd778, transparent: true, opacity: 0.55, side: THREE.DoubleSide })
    );
    footHalo.rotation.x = -Math.PI / 2;
    footHalo.position.y = 0.08;
    kanshan.add(footHalo);

    kanshan.position.set(0, 0, 0.8);
    kanshan.scale.setScalar(1.16);
    kanshan.traverse(ch => { if (ch.isMesh) ch.userData.isKanshan = true; });
    scene.add(kanshan);

    // Speech Bubble projecting cleanly above Liu Kanshan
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
    setTimeout(() => say("点一下地面或六座建筑，我就走过去。", 4200), 500);

    // Footstep dust puffs
    const dustPool = [];
    const dustGeo = new THREE.SphereGeometry(0.14, 8, 6);
    function spawnDust(x, z) {
      const m = new THREE.Mesh(dustGeo, new THREE.MeshBasicMaterial({ color: 0xfbf7ea, transparent: true, opacity: 0.65 }));
      m.position.set(x + (Math.random() - 0.5) * 0.28, 0.16, z + (Math.random() - 0.5) * 0.28);
      m.userData.life = 0;
      scene.add(m);
      dustPool.push(m);
    }

    // ===== Controls (Fixed God's-Eye View: Click/Tap Anywhere to Walk, WASD, Virtual Joystick) =====
    const keys = {};
    const joyVec = { x: 0, y: 0 };
    let moveTarget = null;
    let autoOpenIdx = -1;
    let nearStationIdx = -1;
    let hoverStationIdx = -1;
    let walkPhase = 0;
    let dustClock = 0;
    let jumpAnim = 0;
    let targetRingLife = 0;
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
      targetRing.position.set(st.entryX, 0.09, st.entryZ);
      targetRingLife = 1.0;
      say(`前往「${st.name} · ${st.place}」…`, 2200);
    }

    function triggerOpenStation(idx) {
      jumpAnim = 1.0;
      autoOpenIdx = -1;
      moveTarget = null;
      setTimeout(() => onOpenStation(idx), 160);
    }

    window.addEventListener("keydown", e => {
      if (isPaused) return;
      const tag = (e.target && e.target.tagName) || "";
      if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT") return;
      const k = e.key.toLowerCase();
      if (["w", "a", "s", "d", "arrowup", "arrowdown", "arrowleft", "arrowright"].includes(k)) {
        keys[k] = true; moveTarget = null; autoOpenIdx = -1;
      } else if ((k === "enter" || k === "e" || k === " ") && nearStationIdx >= 0) {
        e.preventDefault(); triggerOpenStation(nearStationIdx);
      }
    });
    window.addEventListener("keyup", e => { keys[e.key.toLowerCase()] = false; });

    // Clean click/tap picking + gentle cursor parallax & landmark hover highlight (NO dizzy dragging!)
    const domEl = renderer.domElement;
    function handleTap(clientX, clientY) {
      const rect = domEl.getBoundingClientRect();
      pointerNdc.x = ((clientX - rect.left) / rect.width) * 2 - 1;
      pointerNdc.y = -((clientY - rect.top) / rect.height) * 2 + 1;
      raycaster.setFromCamera(pointerNdc, camera);

      if (raycaster.intersectObject(kanshan, true).length) {
        jumpAnim = 1.0;
        say(KANSHAN_LINES[lineIdx++ % KANSHAN_LINES.length], 3200);
        return;
      }
      const stHits = raycaster.intersectObjects(clickableMeshes, false);
      if (stHits.length) {
        const sIdx = stHits[0].object.userData.stationIdx;
        if (typeof sIdx === "number") { walkToStation(sIdx, true); return; }
      }
      const gHits = raycaster.intersectObjects([groundMesh, plaza], false);
      if (gHits.length) {
        const pt = gHits[0].point;
        const r = Math.hypot(pt.x, pt.z);
        const maxR = 12.6;
        const gx = r > maxR ? (pt.x / r) * maxR : pt.x;
        const gz = r > maxR ? (pt.z / r) * maxR : pt.z;
        moveTarget = { x: gx, z: gz };
        autoOpenIdx = -1;
        targetRing.position.set(gx, 0.09, gz);
        targetRingLife = 1.0;
      }
    }

    let downPos = null;
    domEl.addEventListener("mousedown", e => { if (e.button === 0) downPos = { x: e.clientX, y: e.clientY }; });
    domEl.addEventListener("mouseup", e => {
      if (!downPos) return;
      if (Math.hypot(e.clientX - downPos.x, e.clientY - downPos.y) < 10) handleTap(e.clientX, e.clientY);
      downPos = null;
    });
    // Whisper-gentle parallax + landmark hover check on desktop mouse move
    let hoverThrottle = 0;
    domEl.addEventListener("mousemove", e => {
      const rect = domEl.getBoundingClientRect();
      const nx = ((e.clientX - rect.left) / rect.width) * 2 - 1;
      const ny = ((e.clientY - rect.top) / rect.height) * 2 - 1;
      mouseParX = nx;
      mouseParY = ny;
      const now = performance.now();
      if (now - hoverThrottle > 65) {
        hoverThrottle = now;
        pointerNdc.set(nx, -ny);
        raycaster.setFromCamera(pointerNdc, camera);
        const hits = raycaster.intersectObjects(clickableMeshes, false);
        hoverStationIdx = hits.length && typeof hits[0].object.userData.stationIdx === "number" ? hits[0].object.userData.stationIdx : -1;
      }
    });
    domEl.addEventListener("mouseleave", () => { mouseParX = 0; mouseParY = 0; hoverStationIdx = -1; });
    domEl.addEventListener("wheel", e => {
      e.preventDefault();
      userZoom = Math.max(0.84, Math.min(1.14, userZoom + e.deltaY * 0.00035));
    }, { passive: false });
    let tStart = null;
    domEl.addEventListener("touchstart", e => {
      if (e.changedTouches.length) tStart = { x: e.changedTouches[0].clientX, y: e.changedTouches[0].clientY };
    }, { passive: true });
    domEl.addEventListener("touchend", e => {
      if (!tStart || !e.changedTouches.length) return;
      const t = e.changedTouches[0];
      if (Math.hypot(t.clientX - tStart.x, t.clientY - tStart.y) < 14) handleTap(t.clientX, t.clientY);
      tStart = null;
    });

    // ===== Animation Loop =====
    let prevT = performance.now();
    let rafId = 0;
    const projVec = new THREE.Vector3();

    const daySkyTop = new THREE.Color(0x6daeb0), nightSkyTop = new THREE.Color(0x071316);
    const daySkyBot = new THREE.Color(0xeef3e5), nightSkyBot = new THREE.Color(0x132f33);
    const daySunCol = new THREE.Color(0xffecc9), nightSunCol = new THREE.Color(0x7cb6c4);
    const dayTint = new THREE.Color(0xffffff), nightMeadowTint = new THREE.Color(0x4b6e68), nightLakeTint = new THREE.Color(0x284e57);
    const dayHill1 = new THREE.Color(0x458064), nightHill1 = new THREE.Color(0x1e3f38);
    const dayHill2 = new THREE.Color(0x3b7359), nightHill2 = new THREE.Color(0x183630);
    const dayBlos = new THREE.Color(0xf4a8a3), nightBlos = new THREE.Color(0x7c5c63);

    function tick(now) {
      if (isPaused) { rafId = 0; return; }
      rafId = requestAnimationFrame(tick);
      const dt = Math.min((now - prevT) / 1000, 0.05);
      prevT = now;
      const tSec = now * 0.001;

      // 1. Day/Night atmospheric transition
      const targetNight = isNight ? 1 : 0;
      if (Math.abs(nightBlend - targetNight) > 0.001) {
        nightBlend += (targetNight - nightBlend) * Math.min(1, dt * 3.4);
        scene.background.copy(dayFogColor).lerp(nightFogColor, nightBlend);
        scene.fog.color.copy(scene.background);
        skyUniforms.topColor.value.copy(daySkyTop).lerp(nightSkyTop, nightBlend);
        skyUniforms.bottomColor.value.copy(daySkyBot).lerp(nightSkyBot, nightBlend);
        sunLight.color.copy(daySunCol).lerp(nightSunCol, nightBlend);
        sunLight.intensity = 1.08 - nightBlend * 0.76;
        hemiLight.intensity = 0.68 - nightBlend * 0.42;
        rimLight.intensity = 0.36 - nightBlend * 0.14;
        meadowMat.color.copy(dayTint).lerp(nightMeadowTint, nightBlend);
        lakeMat.color.copy(dayTint).lerp(nightLakeTint, nightBlend);
        hillMat1.color.copy(dayHill1).lerp(nightHill1, nightBlend);
        hillMat2.color.copy(dayHill2).lerp(nightHill2, nightBlend);
        blossomMat.color.copy(dayBlos).lerp(nightBlos, nightBlend);
        starMat.opacity = nightBlend * 0.92;
        moteMat.opacity = 0.42 + nightBlend * 0.58;
        lanternGlowMats.forEach(m => { m.emissiveIntensity = 0.65 + nightBlend * 2.15; });
        nightPointLights.forEach(l => { l.intensity = 0.28 + nightBlend * 2.8; });
      }

      // 2. Liu Kanshan movement (screen-aligned X/Z since camera is fixed looking North)
      let vx = 0, vz = 0;
      const kbX = (keys["d"] || keys["arrowright"] ? 1 : 0) - (keys["a"] || keys["arrowleft"] ? 1 : 0);
      const kbY = (keys["s"] || keys["arrowdown"] ? 1 : 0) - (keys["w"] || keys["arrowup"] ? 1 : 0);
      let inX = kbX + joyVec.x;
      let inY = kbY + joyVec.y;
      const inLen = Math.hypot(inX, inY);
      const speed = 6.2;

      if (inLen > 0.08) {
        moveTarget = null; autoOpenIdx = -1;
        const norm = Math.min(1, inLen);
        const ix = (inX / inLen) * norm;
        const iy = (inY / inLen) * norm;
        const c = Math.cos(curYaw), s = Math.sin(curYaw);
        vx = (ix * c + iy * s) * speed;
        vz = (-ix * s + iy * c) * speed;
      } else if (moveTarget) {
        const dx = moveTarget.x - kanshan.position.x;
        const dz = moveTarget.z - kanshan.position.z;
        const dist = Math.hypot(dx, dz);
        if (dist < 0.3) {
          moveTarget = null;
          if (autoOpenIdx >= 0) triggerOpenStation(autoOpenIdx);
        } else {
          const spd = Math.min(speed, dist * 4.8 + 1.4);
          vx = (dx / dist) * spd;
          vz = (dz / dist) * spd;
        }
      }

      const curSpeed = Math.hypot(vx, vz);
      if (curSpeed > 0.05) {
        let nx = kanshan.position.x + vx * dt;
        let nz = kanshan.position.z + vz * dt;
        const r = Math.hypot(nx, nz);
        if (r > 12.8) { nx = (nx / r) * 12.8; nz = (nz / r) * 12.8; }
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

        const desiredYaw = Math.atan2(vx, vz);
        let diff = desiredYaw - kanshan.rotation.y;
        while (diff > Math.PI) diff -= Math.PI * 2;
        while (diff < -Math.PI) diff += Math.PI * 2;
        kanshan.rotation.y += diff * Math.min(1, dt * 12);

        walkPhase += dt * 13.0;
        const stride = Math.sin(walkPhase);
        const hop = Math.abs(Math.sin(walkPhase)) * 0.24;
        legL.rotation.x = stride * 0.68;
        legR.rotation.x = -stride * 0.68;
        armL.rotation.x = -stride * 0.58;
        armR.rotation.x = stride * 0.58;
        kanshanBodyGroup.position.y = hop;
        kanshanBodyGroup.rotation.z = stride * 0.065;
        kanshanBodyGroup.rotation.x = 0.08;
        tail.rotation.y = stride * 0.38;
        contactShadow.scale.setScalar(1 - hop * 0.52);

        dustClock += dt;
        if (dustClock > 0.14) { dustClock = 0; spawnDust(nx, nz); }
      } else {
        legL.rotation.x *= 0.85; legR.rotation.x *= 0.85;
        armL.rotation.x *= 0.85; armR.rotation.x *= 0.85;
        kanshanBodyGroup.rotation.z *= 0.85; kanshanBodyGroup.rotation.x *= 0.85;
        const breath = Math.sin(tSec * 2.4) * 0.025;
        kanshanBodyGroup.scale.set(1 - breath * 0.5, 1 + breath, 1 - breath * 0.5);
        kanshanBodyGroup.position.y = 0;
        earL.rotation.z = 0.14 + Math.sin(tSec * 2.0) * 0.035;
        earR.rotation.z = -0.14 - Math.sin(tSec * 2.0) * 0.035;
        contactShadow.scale.setScalar(1);
      }

      footHalo.scale.setScalar(1 + Math.sin(tSec * 3.0) * 0.06);

      if (jumpAnim > 0) {
        jumpAnim = Math.max(0, jumpAnim - dt * 2.3);
        kanshanBodyGroup.position.y += Math.sin(jumpAnim * Math.PI) * 0.92;
        armL.rotation.z = -Math.sin(jumpAnim * Math.PI) * 0.92;
        armR.rotation.z = Math.sin(jumpAnim * Math.PI) * 0.92;
      } else {
        armL.rotation.z *= 0.85; armR.rotation.z *= 0.85;
      }

      // 3. Station proximity & hover highlights
      let closestIdx = -1, closestDist = 2.75;
      stationObjects.forEach(so => {
        const d = Math.hypot(kanshan.position.x - so.st.entryX, kanshan.position.z - so.st.entryZ);
        const active = d < 2.75;
        const hovered = hoverStationIdx === so.st.idx;
        if (d < closestDist) { closestDist = d; closestIdx = so.st.idx; }
        const pulse = 1 + Math.sin(tSec * 3.2 + so.st.idx) * 0.06;
        so.ringOuter.scale.setScalar((active || hovered) ? pulse * 1.18 : pulse);
        so.ringOuter.material.opacity = active ? 0.96 : (hovered ? 0.84 : 0.56);
        so.ringFill.material.opacity = active ? 0.30 : (hovered ? 0.22 : 0.12);
        so.aura.material.opacity = active ? (0.24 + Math.sin(tSec * 4) * 0.05) : (hovered ? 0.16 : 0.08);
        so.lbl.classList.toggle("near", active || hovered);
      });
      if (closestIdx !== nearStationIdx) {
        nearStationIdx = closestIdx;
        onNearChange(nearStationIdx >= 0 ? STATIONS[nearStationIdx] : null);
      }

      // Luminous curved path-guide dots when walking to a clicked destination
      if (moveTarget) {
        const pdx = moveTarget.x - kanshan.position.x;
        const pdz = moveTarget.z - kanshan.position.z;
        const pdist = Math.hypot(pdx, pdz);
        pathDots.forEach((dm, idx) => {
          const frac = (idx + 1) / (pathDotCount + 1);
          if (pdist < 0.7) { dm.material.opacity = 0; return; }
          dm.position.x = kanshan.position.x + pdx * frac;
          dm.position.z = kanshan.position.z + pdz * frac;
          dm.position.y = 0.14 + Math.sin(frac * Math.PI) * 0.18 + Math.sin(tSec * 4 - idx * 0.6) * 0.04;
          dm.material.opacity = (0.35 + Math.sin(tSec * 4.5 - idx * 0.7) * 0.25) * Math.min(1, pdist / 2.2);
          dm.scale.setScalar(0.8 + Math.sin(frac * Math.PI) * 0.35);
        });
      } else {
        pathDots.forEach(dm => { dm.material.opacity *= 0.8; });
      }

      if (targetRingLife > 0) {
        targetRingLife = Math.max(0, targetRingLife - dt * 1.4);
        targetRing.material.opacity = targetRingLife * 0.85;
        targetRing.scale.setScalar(1 + (1 - targetRingLife) * 1.0);
      }

      // 4. Living Diorama Animations (trees, bamboo, clouds, boat, koi fish, astrolabe, orbs, smoke, motes)
      trees.forEach(tr => { tr.rotation.z = Math.sin(tSec * 1.1 + tr.userData.phase) * 0.022; });
      animRefs.bamboo.forEach(bm => { bm.rotation.z = Math.sin(tSec * 1.5 + bm.userData.phase) * 0.035; });
      clouds.forEach(c => { c.position.x = c.userData.baseX + Math.sin(tSec * 0.07 * c.userData.speed) * 6.5; });
      rippleRings.forEach((rr, i) => { rr.scale.setScalar(1 + ((tSec * 0.11 + i * 0.33) % 1) * 0.11); });
      boat.position.y = -0.64 + Math.sin(tSec * 1.6) * 0.04;
      boat.rotation.z = Math.sin(tSec * 1.3) * 0.03;
      koiList.forEach(k => {
        const a = tSec * k.cfg.sp + k.cfg.ph;
        const kx = k.cfg.cx + Math.cos(a) * k.cfg.rx;
        const kz = k.cfg.cz + Math.sin(a) * k.cfg.rz;
        const tx = -Math.sin(a) * k.cfg.rx;
        const tz = Math.cos(a) * k.cfg.rz;
        k.g.position.x = kx;
        k.g.position.z = kz;
        k.g.rotation.y = Math.atan2(tx, tz);
        k.tail.rotation.y = Math.sin(tSec * 8 + k.cfg.ph) * 0.42;
      });
      animRefs.astrolabeRings.forEach(rg => { rg.rotation.y += dt * rg.userData.sp; rg.rotation.x += dt * rg.userData.sp * 0.35; });
      animRefs.ideaOrbs.forEach(o => { o.position.y = o.userData.baseY + Math.sin(tSec * 2.1 + o.userData.phase) * 0.17; o.rotation.y += dt * 0.9; });
      animRefs.lanterns.forEach((l, i) => { l.rotation.z = Math.sin(tSec * 1.6 + i) * 0.07; });
      animRefs.smokePuffs.forEach(p => {
        const cyc = (tSec * 0.35 + p.userData.phase) % 1;
        p.position.y = 3.45 + cyc * 1.8;
        p.scale.setScalar(0.65 + cyc * 1.1);
        p.material.opacity = Math.sin(cyc * Math.PI) * 0.52;
      });
      const mArr = moteGeo.attributes.position.array;
      for (let i = 0; i < moteCount; i++) {
        mArr[i * 3 + 1] = moteSeed[i].y0 + Math.sin(tSec * moteSeed[i].sp + i) * 0.45;
      }
      moteGeo.attributes.position.needsUpdate = true;

      const pArr = petalGeo.attributes.position.array;
      for (let i = 0; i < petalCount; i++) {
        pArr[i * 3] += dt * petalSeed[i].vx + Math.sin(tSec + petalSeed[i].ph) * dt * 0.22;
        pArr[i * 3 + 1] -= dt * petalSeed[i].vy;
        if (pArr[i * 3 + 1] < 0.25) {
          pArr[i * 3 + 1] = 5.5 + Math.random() * 1.5;
          pArr[i * 3] = (Math.random() - 0.5) * 20;
          pArr[i * 3 + 2] = (Math.random() - 0.5) * 18;
        }
      }
      petalGeo.attributes.position.needsUpdate = true;

      for (let i = dustPool.length - 1; i >= 0; i--) {
        const dp = dustPool[i];
        dp.userData.life += dt * 2.2;
        if (dp.userData.life >= 1) {
          scene.remove(dp); dp.material.dispose(); dustPool.splice(i, 1);
        } else {
          dp.position.y += dt * 0.45;
          dp.scale.setScalar(1 + dp.userData.life * 0.85);
          dp.material.opacity = (1 - dp.userData.life) * 0.58;
        }
      }

      // 5. Weighted Spring God's-Eye Camera (rock-steady composition + gentle 18% focus breathing & landmark zoom!)
      curYaw += (targetYaw - curYaw) * Math.min(1, dt * 4.2);
      const focusZoom = nearStationIdx >= 0 ? 0.90 : 1.0;
      const effDist = baseCamDist * userZoom * focusZoom;
      const nearSt = nearStationIdx >= 0 ? STATIONS[nearStationIdx] : null;
      // Softly lean focus 18% toward Liu Kanshan (plus tiny touch toward nearby landmark) — NEVER dizzy!
      const lookX = kanshan.position.x * 0.18 + (nearSt ? nearSt.x * 0.08 : 0);
      const lookZ = 0.35 + kanshan.position.z * 0.16 + (nearSt ? nearSt.z * 0.08 : 0);
      const breathY = Math.sin(tSec * 0.55) * 0.18;

      const sinY = Math.sin(curYaw), cosY = Math.cos(curYaw);
      const horizR = effDist * Math.cos(baseCamElev);
      // Whisper-quiet mouse parallax (±1.05 world units on desktop)
      const parSide = mouseParX * 1.05;
      const parUp = -mouseParY * 0.55;
      const wantX = lookX + sinY * horizR + cosY * parSide;
      const wantY = effDist * Math.sin(baseCamElev) + breathY + parUp;
      const wantZ = lookZ + cosY * horizR - sinY * parSide;

      const damp = Math.min(1, dt * 2.6);
      curCamPos.x += (wantX - curCamPos.x) * damp;
      curCamPos.y += (wantY - curCamPos.y) * damp;
      curCamPos.z += (wantZ - curCamPos.z) * damp;
      curLookAt.x += (lookX - curLookAt.x) * damp;
      curLookAt.y += (0.25 - curLookAt.y) * damp;
      curLookAt.z += (lookZ - curLookAt.z) * damp;

      camera.position.copy(curCamPos);
      camera.lookAt(curLookAt);
      renderer.render(scene, camera);

      // 5. Project floating labels & speech bubble cleanly inside screen bounds
      const cw = container.clientWidth || window.innerWidth;
      const ch = container.clientHeight || window.innerHeight;
      const padX = cw <= 500 ? 48 : 80;
      const padTop = cw <= 500 ? 74 : 64;
      const padBot = cw <= 500 ? 116 : 86;

      stationObjects.forEach(so => {
        projVec.copy(so.labelAnchor).project(camera);
        if (projVec.z > 1) {
          so.lbl.style.opacity = "0"; so.lbl.style.pointerEvents = "none";
        } else {
          const sx = Math.max(padX, Math.min(cw - padX, (projVec.x * 0.5 + 0.5) * cw));
          const sy = Math.max(padTop, Math.min(ch - padBot, (-projVec.y * 0.5 + 0.5) * ch));
          so.lbl.style.opacity = "1"; so.lbl.style.pointerEvents = "auto";
          so.lbl.style.transform = `translate(-50%, -50%) translate3d(${sx.toFixed(1)}px, ${sy.toFixed(1)}px, 0)`;
        }
      });

      if (speechEl.classList.contains("show")) {
        projVec.set(kanshan.position.x, 3.1, kanshan.position.z).project(camera);
        const sx = Math.max(120, Math.min(cw - 120, (projVec.x * 0.5 + 0.5) * cw));
        const sy = Math.max(76, Math.min(ch - 120, (-projVec.y * 0.5 + 0.5) * ch));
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
        say(isNight ? "夜色落下来了，整座小岛都亮起暖灯了。" : "天亮了，湖面泛着青绿山色。", 2600);
        return isNight;
      },
      setNight(v) { isNight = !!v; onModeChange(isNight); },
      enterCurrent() { if (nearStationIdx >= 0) triggerOpenStation(nearStationIdx); },
      pause() { isPaused = true; },
      resume() {
        if (!isPaused) return;
        isPaused = false;
        prevT = performance.now();
        computeCameraMetrics();
        if (!rafId) rafId = requestAnimationFrame(tick);
      },
      rotateStep(dir) {
        targetYaw += (dir >= 0 ? 1 : -1) * (Math.PI / 4);
      },
      say,
      resetView() { targetYaw = 0; userZoom = 1.0; moveTarget = { x: 0, z: 0.8 }; autoOpenIdx = -1; }
    };
  }

  global.Kanshan3D = { create: createKanshanWorld, STATIONS };
})(window);
