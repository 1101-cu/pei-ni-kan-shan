#!/usr/bin/env node
"use strict";

/**
 * 《陪你看山》云端全栈服务 (Zero-Dependency Node.js 18+/20+/22+)
 * - 静态托管 web/ (含 3D 五峰小岛 + 自动 Gzip 压缩 + 强缓存)
 * - 服务端安全代理 DeepSeek / OpenAI 兼容大模型 & 知乎直答 (评委零配置免 Key)
 * - 接入知乎开放平台官方 API：zhihu_search (站内真实问答) + hot_list (实时热榜) + 30min 缓存
 * - 云端持久化 Idea 开源社区仓库 (Star / Fork / Commit / Issue / AI 挑刺 / PR / Merge)
 * - 真实跨设备双人深夜圆桌房间 (6位桌号邀请好友同桌 / 独坐真AI知乎伙伴匹配 / 看山主持退场)
 * - 内置单 IP 频控 + 全站每日调用上限保护
 */

const http = require("node:http");
const https = require("node:https");
const fs = require("node:fs");
const path = require("node:path");
const zlib = require("node:zlib");
const crypto = require("node:crypto");

const ROOT_DIR = path.resolve(__dirname, "..");
const WEB_DIR = path.join(ROOT_DIR, "web");
const DATA_DIR = path.join(__dirname, "data");
const STORE_PATH = path.join(DATA_DIR, "store.json");

// ===== Lightweight .env Loader (Zero external packages) =====
function loadEnvFile(filePath) {
  if (!fs.existsSync(filePath)) return;
  const lines = fs.readFileSync(filePath, "utf8").split(/\r?\n/);
  for (const raw of lines) {
    const line = raw.trim();
    if (!line || line.startsWith("#")) continue;
    const eq = line.indexOf("=");
    if (eq <= 0) continue;
    const k = line.slice(0, eq).trim();
    let v = line.slice(eq + 1).trim();
    if ((v.startsWith('"') && v.endsWith('"')) || (v.startsWith("'") && v.endsWith("'"))) {
      v = v.slice(1, -1);
    }
    if (!(k in process.env)) process.env[k] = v;
  }
}
loadEnvFile(path.join(__dirname, ".env"));
loadEnvFile(path.join(ROOT_DIR, ".env"));

function cleanSecret(val) {
  const s = String(val || "").trim();
  if (!s || /^(sk-)?your-/i.test(s)) return "";
  return s;
}

const CFG = {
  port: Number(process.env.PORT || 3000),
  host: process.env.HOST || "0.0.0.0",
  llmBaseUrl: (process.env.LLM_BASE_URL || "https://api.deepseek.com").replace(/\/+$/, ""),
  llmApiKey: cleanSecret(process.env.LLM_API_KEY),
  llmModelFast: (process.env.LLM_MODEL_FAST || "deepseek-chat").trim(),
  llmModelReasoner: (process.env.LLM_MODEL_REASONER || "deepseek-reasoner").trim(),
  llmModelChat: (process.env.LLM_MODEL_CHAT || "deepseek-chat").trim(),
  zhihuSecret: cleanSecret(process.env.ZHIHU_ACCESS_SECRET),
  zhihuOAuthAppId: cleanSecret(process.env.ZHIHU_OAUTH_APP_ID),
  zhihuOAuthAppKey: cleanSecret(process.env.ZHIHU_OAUTH_APP_KEY),
  zhihuOAuthRedirectUri: cleanSecret(process.env.ZHIHU_OAUTH_REDIRECT_URI),
  zhihuOAuthAuthorizeUrl: (process.env.ZHIHU_OAUTH_AUTHORIZE_URL || "https://openapi.zhihu.com/authorize").trim(),
  zhihuOAuthTokenUrl: (process.env.ZHIHU_OAUTH_TOKEN_URL || "https://openapi.zhihu.com/access_token").trim(),
  zhihuOAuthUserUrl: (process.env.ZHIHU_OAUTH_USER_URL || "https://openapi.zhihu.com/user").trim(),
  zhihuUserContentsUrl: (process.env.ZHIHU_USER_CONTENTS_URL || "https://developer.zhihu.com/api/v1/user/contents").trim(),
  dailyAiLimit: Number(process.env.DAILY_AI_LIMIT || 600),
  rateLimit10m: Number(process.env.RATE_LIMIT_PER_10M || 45),
  enableZhidaModel: (process.env.ENABLE_ZHIDA_MODEL || "true").toLowerCase() !== "false"
};

function isOAuthConfigured() {
  return !!(CFG.zhihuOAuthAppId && CFG.zhihuOAuthAppKey && CFG.zhihuOAuthRedirectUri);
}

const CRISIS_RE = /(不想活|活不下去|自杀|轻生|跳楼|割腕|吞药|结束生命|了结自己|伤害自己|真想死|我想死|想去死)/i;
const CRISIS_REPLY =
  "我注意到你现在正经历非常艰难的时刻。作为 AI，我先退出角色陪伴——我不能提供专业诊断或治疗，但真心希望你能立刻联系身边的亲友、信任的人或正规医疗与专业心理支持机构。\n\n如此刻处于紧急危险中，请立即拨打 110 或 120 寻求现场帮助。";

const MIME = {
  ".html": "text/html; charset=utf-8",
  ".js": "application/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".svg": "image/svg+xml",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".ico": "image/x-icon",
  ".txt": "text/plain; charset=utf-8"
};

// ===== Default Seed Repositories for Idea Open-Source Community =====
const DEFAULT_REPOS = [
  {
    id: "repo-intern", title: "实习试映间：入职前试过一天", author: "@林小满", tags: ["职场", "实习", "求职体验"],
    license: "CC-BY 署名开源（自由复用）", version: "v1.1", stars: 128, starred: false, owned: false,
    forkedFromId: "", forkedFromLabel: "",
    readme: "## 问题与痛点\n第一次找实习的大学生往往只看公司名气，入职后才发现日常工作和想象落差极大（比如冲着用户研究去，每天却在整理表格）。\n\n## 核心创意\n把岗位 JD 升级为「入职前 10 分钟试映间」：由在职学长/面试官把该岗位真实的一天拆成 3 张脱敏任务卡。候选人接 Offer 前抽一张试做 10 分钟，再决定是否真的喜欢这份工作。\n\n## 最小验证步骤\n邀请 6 位求职同学分成两组：A 组只读 JD，B 组试做 1 张任务卡，对比面试时能问出多少具体日常问题。",
    contributors: ["@林小满", "@陈·考据"],
    commits: [
      { v: "v1.1", by: "@林小满", msg: "合并 @陈·考据 建议，明确任务卡脱敏与 10 分钟限时", at: "12/01 18:20" },
      { v: "v1.0", by: "@林小满", msg: "初始化开源创意仓库", at: "11/30 14:10" }
    ],
    issues: [
      { num: 2, title: "面试官凭什么花时间写脱敏任务卡？", tag: "可行性质疑", author: "@陈·考据", body: "如果只靠招聘方自觉提供，大概率流于形式。能不能先由知乎上刚结束实习的学长学姐众包编写第一批？", at: "12/01 21:00", resolved: false, replies: ["@林小满：好问题！第一阶段确实应该由知乎高赞答主众包脱敏任务卡。"] },
      { num: 1, title: "寻找一起做首批 10 张产品/研发任务卡的队友", tag: "寻找队友", author: "@林小满", body: "已收集 3 份用研与前端真实日程，欢迎做过不同岗位的同学直接提 PR 补充。", at: "12/01 11:00", resolved: false, replies: [] }
    ],
    prs: [
      { num: 1, title: "拆成「忙碌日」与「普通日」双卡片对比", author: "@大鹏·行动", summary: "单张卡片容易以偏概全，双卡片能直观暴露峰值工作压力。", addition: "将试做任务卡分为「普通日常日」与「项目冲刺日」两种版本：候选人各体验 5 分钟，圈出落差最大的一环，直接生成面试反问清单供下一届参考。", at: "12/05 09:15", status: "待合并" }
    ]
  },
  {
    id: "repo-elder", title: "社区老人「一句话帮办」互助地图", author: "@陈阿婆的邻居", tags: ["公益", "社区生活", "适老化"],
    license: "CC-BY 署名开源（自由复用）", version: "v1.2", stars: 215, starred: false, owned: false,
    forkedFromId: "", forkedFromLabel: "",
    readme: "## 问题与痛点\n独居老人遇到手机连不上医保、换灯泡、医院自助挂号这类小事，子女不在身边，找家政又太贵太麻烦。\n\n## 核心创意\n以小区楼栋为单位建立低门槛「一句话帮办」卡片墙，顺路的年轻邻居顺手帮办 10 分钟，换取社区公益积分或楼下商户早餐券。\n\n## 最小验证步骤\n在 300 户老旧小区物业大厅放一块大字磁贴板 + 微信群试跑两周，统计真实接单率。",
    contributors: ["@陈阿婆的邻居", "@小满·亲历", "@温·温柔"],
    commits: [
      { v: "v1.2", by: "@小满·亲历", msg: "合并 PR #1：补充物业大厅实体磁贴板过渡方案", at: "12/01 16:00" },
      { v: "v1.1", by: "@温·温柔", msg: "增加物业见证与公共区域交接安全机制", at: "11/29 20:10" },
      { v: "v1.0", by: "@陈阿婆的邻居", msg: "发布开源创意", at: "11/27 10:00" }
    ],
    issues: [
      { num: 1, title: "陌生人上门的安全信任问题怎么兜底？", tag: "可行性质疑", author: "@阿柚·傲娇", body: "……想法挺暖，但独居老人开门让陌生邻居进屋有明显安全风险。第一阶段是不是该限定在物业大厅完成？", at: "11/29 15:00", resolved: true, replies: ["@陈阿婆的邻居：非常对，v1.1 已改为优先在公共空间交接，入户类需物业管家同步在场。"] }
    ],
    prs: [
      { num: 1, title: "用实体磁贴板做社区冷启动", author: "@小满·亲历", summary: "降低老人触网门槛，物业帮忙贴磁贴卡片。", addition: "在物业大厅设置大字磁贴求助板，老人只需口述由保安代贴，年轻人下班顺手揭走认领。", at: "12/01 15:30", status: "已合并" }
    ]
  },
  {
    id: "repo-blind", title: "用「匿名工作日程盲盒」反选公司", author: "@阿柚·傲娇", tags: ["职场", "反常识", "招聘创新"],
    license: "CC-BY 署名开源（自由复用）", version: "v1.0", stars: 76, starred: false, owned: false,
    forkedFromId: "repo-intern", forkedFromLabel: "@林小满 / 实习试映间：入职前试过一天",
    readme: "## 派生说明（Forked from 实习试映间）\n原创意还是先看公司名再试做。我想反过来：把公司名、薪资和光环全部隐去，只展示 5 份真实的周二全天日程表。\n\n## 核心创意\n求职者先盲选最想过和最不想过的一天并写下理由，随后揭晓公司与岗位，用前后落差帮人看清自己到底想要名气还是真实日常。\n\n## 最小验证步骤\n在知乎发一篇含 3 份匿名日程的投票帖，统计揭晓大厂名字前后的选项反转率。",
    contributors: ["@林小满（原作者）", "@阿柚·傲娇"],
    commits: [{ v: "v1.0", by: "@阿柚·傲娇", msg: "从「实习试映间」Fork 派生，改为匿名日程盲选", at: "12/05 01:20" }],
    issues: [
      { num: 1, title: "揭晓后的「选项反转率」可做成知乎年度职场报告", tag: "场景补充", author: "@陈·考据", body: "积累 1 万次匿名盲选样本就能产出一份极具说服力的《求职者光环偏差报告》。", at: "12/05 08:10", resolved: false, replies: [] }
    ],
    prs: []
  },
  {
    id: "repo-5min", title: "深夜失眠交换「明天只做五分钟」任务卡", author: "@温·温柔", tags: ["陪伴", "反拖延", "深夜互动"],
    license: "MIT 开放共创协议", version: "v1.0", stars: 64, starred: false, owned: false,
    forkedFromId: "", forkedFromLabel: "",
    readme: "## 问题与痛点\n深夜焦虑往往因为待办太大（如写完毕业论文），越想越睡不着。\n\n## 核心创意\n睡前把焦虑大事拆成一句「明天只做五分钟」的小卡放进交换池，抽走一位陌生人的卡片留一句不敷衍的提醒，次日互点完成。\n\n## 最小验证步骤\n与深夜圆桌、桌宠联动试跑，统计次日完成点击率。",
    contributors: ["@温·温柔"],
    commits: [{ v: "v1.0", by: "@温·温柔", msg: "发布初始开源创意，向所有人开放共创", at: "12/01 23:40" }],
    issues: [{ num: 1, title: "欢迎开发/设计同学认领做成小程序或桌宠插件", tag: "寻找队友", author: "@温·温柔", body: "本创意完全开源共享，欢迎直接 Fork 或交给模型分配师出原型。", at: "12/01 23:45", resolved: false, replies: [] }],
    prs: []
  }
];

const DEFAULT_ENVELOPES = [
  {
    id: "env-seed-1",
    clientId: "seed-1",
    alias: "西湖边看雾的人",
    content: "第一份实习干了两周，每天都在整理表格和核对格式，看着同期的人都在做核心项目，心里有点发虚。但我又不敢直接问主管，怕显得眼高手低。如果你也经历过这种落差，后来是怎么熬过去的？",
    mood: "职场落差与自我怀疑",
    themes: ["实习", "职场成长", "沟通"],
    summary: "初入职场做基础琐事产生的落差感与沟通犹豫",
    isSeed: true,
    matchedWithId: "",
    matchReason: "",
    createdAt: Date.now() - 86400000,
    at: "12/06 22:15",
    replies: []
  },
  {
    id: "env-seed-2",
    clientId: "seed-2",
    alias: "草稿箱常驻居民",
    content: "每次在知乎写完一篇很认真的长回答，临点发布前都会突然退缩——总觉得评论区会有人抓着我某一句不够严谨的话猛怼。结果草稿箱攒了十几篇，一篇都没发出去。真羡慕那些敢把不完美想法亮出来的人。",
    mood: "表达顾虑与完美主义",
    themes: ["写作", "知乎创作", "表达焦虑"],
    summary: "认真写作却因害怕被批评而把草稿留在草稿箱",
    isSeed: true,
    matchedWithId: "",
    matchReason: "",
    createdAt: Date.now() - 72000000,
    at: "12/06 23:05",
    replies: []
  },
  {
    id: "env-seed-3",
    clientId: "seed-3",
    alias: "凌晨两点的茶水间",
    content: "明明今天也没发生什么大事，但躺下之后脑子就是停不下来，一直在复盘前年的一个决定，又在焦虑明年的事。不想发朋友圈矫情，也不想打扰朋友睡觉，只想把这股悬在半空的感觉装进信封里寄出去。",
    mood: "深夜内耗与思绪过载",
    themes: ["失眠", "内耗", "情绪安放"],
    summary: "深夜独自反刍过去与焦虑未来的失眠时刻",
    isSeed: true,
    matchedWithId: "",
    matchReason: "",
    createdAt: Date.now() - 54000000,
    at: "12/06 23:40",
    replies: []
  },
  {
    id: "env-seed-4",
    clientId: "seed-4",
    alias: "半路出家的造梦人",
    content: "最近脑子里冒出一个很喜欢的小产品点子，下班后断断续续写了一周代码，却突然怀疑「是不是只有我自己觉得有用」。做独立小东西最孤独的瞬间，大概就是对着屏幕不知道该继续打磨还是趁早放弃。",
    mood: "创作孤独与方向迷茫",
    themes: ["独立开发", "创意", "坚持"],
    summary: "业余打磨个人创意作品时的孤独与自我质疑",
    isSeed: true,
    matchedWithId: "",
    matchReason: "",
    createdAt: Date.now() - 36000000,
    at: "12/07 00:01",
    replies: []
  }
];

// ===== Atomic JSON Persistence =====
fs.mkdirSync(DATA_DIR, { recursive: true });
let store = {
  repos: JSON.parse(JSON.stringify(DEFAULT_REPOS)),
  dualRooms: {},
  envelopes: JSON.parse(JSON.stringify(DEFAULT_ENVELOPES)),
  visits: 0,
  oauthLogins: 0
};
if (fs.existsSync(STORE_PATH)) {
  try {
    const loaded = JSON.parse(fs.readFileSync(STORE_PATH, "utf8"));
    if (loaded && Array.isArray(loaded.repos) && loaded.repos.length) {
      store.repos = loaded.repos;
    }
    if (loaded && loaded.dualRooms && typeof loaded.dualRooms === "object") {
      store.dualRooms = loaded.dualRooms;
    }
    if (loaded && Array.isArray(loaded.envelopes) && loaded.envelopes.length) {
      store.envelopes = loaded.envelopes;
    }
    if (loaded && typeof loaded.visits === "number") store.visits = loaded.visits;
    if (loaded && typeof loaded.oauthLogins === "number") store.oauthLogins = loaded.oauthLogins;
  } catch (err) {
    console.warn("[store] failed to read store.json, using default seed:", err.message);
  }
}

let saveTimer = null;
function persistStore() {
  clearTimeout(saveTimer);
  saveTimer = setTimeout(() => {
    try {
      const tmp = STORE_PATH + ".tmp." + process.pid;
      fs.writeFileSync(tmp, JSON.stringify(store, null, 2), "utf8");
      fs.renameSync(tmp, STORE_PATH);
    } catch (err) {
      console.error("[store] persist failed:", err.message);
    }
  }, 150);
}

// ===== Helpers =====
function nowStr() {
  const d = new Date();
  return `${d.getMonth() + 1}/${d.getDate()} ${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`;
}
function nextVer(v) {
  const p = String(v || "v1.0").replace(/^v/i, "").split(".");
  return "v" + (Number(p[0]) || 1) + "." + ((Number(p[1]) || 0) + 1);
}
function getClientIp(req) {
  const xff = req.headers["x-forwarded-for"];
  if (xff) return String(xff).split(",")[0].trim();
  return (req.socket && req.socket.remoteAddress) || "unknown";
}
function readJsonBody(req, maxBytes = 256 * 1024) {
  return new Promise((resolve, reject) => {
    let size = 0;
    const chunks = [];
    req.on("data", c => {
      size += c.length;
      if (size > maxBytes) { reject(new Error("Payload too large")); req.destroy(); return; }
      chunks.push(c);
    });
    req.on("end", () => {
      try {
        const raw = Buffer.concat(chunks).toString("utf8").trim();
        resolve(raw ? JSON.parse(raw) : {});
      } catch (_) {
        reject(new Error("Invalid JSON body"));
      }
    });
    req.on("error", reject);
  });
}
function sendJson(res, status, obj, extraHeaders) {
  const data = Buffer.from(JSON.stringify(obj), "utf8");
  const headers = Object.assign({
    "Content-Type": "application/json; charset=utf-8",
    "Cache-Control": "no-store",
    "Access-Control-Allow-Origin": "*",
    "Access-Control-Allow-Headers": "Content-Type",
    "Access-Control-Allow-Methods": "GET,POST,OPTIONS"
  }, extraHeaders || {});
  res.writeHead(status, headers);
  res.end(data);
}

// ===== Zhihu Hackathon OAuth Session Store (Server-Side Only, Never Exposed to Browser) =====
const oauthIntents = new Map();
const oauthSessions = new Map();

function parseCookies(req) {
  const out = {};
  const raw = String(req.headers.cookie || "");
  for (const part of raw.split(";")) {
    const idx = part.indexOf("=");
    if (idx <= 0) continue;
    const k = part.slice(0, idx).trim();
    const v = part.slice(idx + 1).trim();
    try { out[k] = decodeURIComponent(v); } catch (_) { out[k] = v; }
  }
  return out;
}

function isSecureReq(req) {
  const proto = String(req.headers["x-forwarded-proto"] || "").toLowerCase().split(",")[0].trim();
  return proto === "https" || !!(req.socket && req.socket.encrypted);
}

function makeCookie(name, val, opts = {}) {
  const parts = [`${name}=${encodeURIComponent(val)}`, `Path=${opts.path || "/"}`];
  if (opts.maxAge !== undefined) parts.push(`Max-Age=${Math.max(0, Math.floor(opts.maxAge))}`);
  if (opts.httpOnly !== false) parts.push("HttpOnly");
  parts.push(`SameSite=${opts.sameSite || "Lax"}`);
  if (opts.secure) parts.push("Secure");
  return parts.join("; ");
}

function getActiveSession(req) {
  const cookies = parseCookies(req);
  const sid = cookies.ks_sid;
  if (!sid) return null;
  const sess = oauthSessions.get(sid);
  if (!sess) return null;
  if (Date.now() >= sess.expiresAt) {
    oauthSessions.delete(sid);
    return null;
  }
  return Object.assign({ sid }, sess);
}

function parseJsonLosslessUid(rawText) {
  // Preserve 64-bit integer uid losslessly as string before JSON.parse
  const safe = String(rawText || "").replace(/("uid"\s*:\s*)(\d{15,})/g, '$1"$2"');
  return JSON.parse(safe);
}

function httpsRequestForm(urlStr, headers, formObj, timeoutMs = 20000) {
  return new Promise((resolve, reject) => {
    const u = new URL(urlStr);
    const params = new URLSearchParams();
    for (const [k, v] of Object.entries(formObj || {})) params.set(k, String(v));
    const payload = Buffer.from(params.toString(), "utf8");
    const reqHeaders = Object.assign({
      "Accept": "application/json",
      "Content-Type": "application/x-www-form-urlencoded",
      "Content-Length": payload.length
    }, headers || {});
    const mod = u.protocol === "http:" ? http : https;
    const req = mod.request({
      hostname: u.hostname,
      port: u.port || (u.protocol === "http:" ? 80 : 443),
      path: u.pathname + u.search,
      method: "POST",
      headers: reqHeaders,
      timeout: timeoutMs
    }, res => {
      const chunks = [];
      res.on("data", c => chunks.push(c));
      res.on("end", () => {
        const txt = Buffer.concat(chunks).toString("utf8");
        let parsed = null;
        try { parsed = parseJsonLosslessUid(txt); } catch (_) {}
        resolve({ status: res.statusCode, data: parsed, raw: txt });
      });
    });
    req.on("timeout", () => { req.destroy(); reject(new Error("OAuth token request timeout")); });
    req.on("error", reject);
    req.write(payload);
    req.end();
  });
}

function httpsGetRaw(urlStr, headers, timeoutMs = 15000) {
  return new Promise((resolve, reject) => {
    const u = new URL(urlStr);
    const mod = u.protocol === "http:" ? http : https;
    const req = mod.request({
      hostname: u.hostname,
      port: u.port || (u.protocol === "http:" ? 80 : 443),
      path: u.pathname + u.search,
      method: "GET",
      headers: Object.assign({ "Accept": "application/json" }, headers || {}),
      timeout: timeoutMs
    }, res => {
      const chunks = [];
      res.on("data", c => chunks.push(c));
      res.on("end", () => {
        const txt = Buffer.concat(chunks).toString("utf8");
        let parsed = null;
        try { parsed = parseJsonLosslessUid(txt); } catch (_) {}
        resolve({ status: res.statusCode, data: parsed, raw: txt });
      });
    });
    req.on("timeout", () => { req.destroy(); reject(new Error("Upstream GET timeout")); });
    req.on("error", reject);
    req.end();
  });
}

function extractOAuthToken(resp) {
  if (!resp || resp.status < 200 || resp.status >= 300 || !resp.data || typeof resp.data !== "object") return null;
  const d = resp.data;
  if (d.code !== undefined && d.code !== 20000 && d.code !== 0 && !d.access_token) return null;
  const payload = (d.data && typeof d.data === "object" && d.data.access_token) ? d.data : d;
  if (!payload.access_token || typeof payload.access_token !== "string") return null;
  return {
    accessToken: payload.access_token,
    expiresIn: Math.max(60, Number(payload.expires_in || 3600))
  };
}

function extractOAuthUser(resp) {
  if (!resp || resp.status < 200 || resp.status >= 300 || !resp.data || typeof resp.data !== "object") return null;
  const d = resp.data;
  if (d.code !== undefined && d.code !== 20000 && d.code !== 0) return null;
  const u = (d.data && typeof d.data === "object") ? d.data : d;
  if (!u || typeof u !== "object") return null;
  const uid = u.uid !== undefined && u.uid !== null ? String(u.uid) : "";
  const hashId = String(u.hash_id || "").trim();
  const fullname = String(u.fullname || "").trim();
  if (!uid && !hashId && !fullname) return null;
  return {
    uid,
    hashId,
    fullname: fullname || "知乎创作者",
    headline: String(u.headline || "").trim().slice(0, 80),
    avatarUrl: String(u.avatar_path || u.avatar_url || "").trim(),
    url: String(u.url || "").trim()
  };
}

function resolveAuthorName(req, rawAuthor, fallback) {
  const generic = new Set(["", "云端共创者", "共创者", "知乎访客", "共创队友", "我"]);
  const cleaned = String(rawAuthor || "").trim().replace(/^@+/, "");
  if (!generic.has(cleaned)) return ("@" + cleaned).slice(0, 24);
  const sess = getActiveSession(req);
  if (sess && sess.user && sess.user.fullname) return ("@" + sess.user.fullname).slice(0, 24);
  return ("@" + (cleaned || fallback)).slice(0, 24);
}

// ===== Rate Limit & Daily AI Cap =====
const ipHits = new Map();
let dailyDayKey = new Date().toISOString().slice(0, 10);
let dailyAiCount = 0;

function checkAiQuota(ip) {
  const today = new Date().toISOString().slice(0, 10);
  if (today !== dailyDayKey) { dailyDayKey = today; dailyAiCount = 0; }
  if (dailyAiCount >= CFG.dailyAiLimit) {
    return { ok: false, reason: "今日云端体验池额度已达保护上限，你仍可点右上角「连接真 AI」填入个人 Key 继续体验。" };
  }
  const now = Date.now();
  const win = 10 * 60 * 1000;
  const arr = (ipHits.get(ip) || []).filter(ts => now - ts < win);
  if (arr.length >= CFG.rateLimit10m) {
    return { ok: false, reason: "请求过于频繁，请稍等几分钟后再试（或使用自己的 API Key）。" };
  }
  arr.push(now);
  ipHits.set(ip, arr);
  dailyAiCount++;
  return { ok: true };
}

// ===== Outbound HTTPS JSON Helper =====
function httpsRequestJson(urlStr, method, headers, bodyObj, timeoutMs = 45000) {
  return new Promise((resolve, reject) => {
    const u = new URL(urlStr);
    const payload = bodyObj ? Buffer.from(JSON.stringify(bodyObj), "utf8") : null;
    const reqHeaders = Object.assign({ "Accept": "application/json" }, headers || {});
    if (payload) {
      reqHeaders["Content-Type"] = "application/json";
      reqHeaders["Content-Length"] = payload.length;
    }
    const mod = u.protocol === "http:" ? http : https;
    const req = mod.request({
      hostname: u.hostname,
      port: u.port || (u.protocol === "http:" ? 80 : 443),
      path: u.pathname + u.search,
      method,
      headers: reqHeaders,
      timeout: timeoutMs
    }, res => {
      const chunks = [];
      res.on("data", c => chunks.push(c));
      res.on("end", () => {
        const txt = Buffer.concat(chunks).toString("utf8");
        let parsed = null;
        try { parsed = JSON.parse(txt); } catch (_) {}
        if (res.statusCode >= 200 && res.statusCode < 300) {
          resolve({ status: res.statusCode, data: parsed, raw: txt });
        } else {
          const msg = (parsed && (parsed.error?.message || parsed.Message || parsed.msg)) || ("HTTP " + res.statusCode);
          reject(new Error(msg));
        }
      });
    });
    req.on("timeout", () => { req.destroy(); reject(new Error("Upstream request timeout")); });
    req.on("error", reject);
    if (payload) req.write(payload);
    req.end();
  });
}

// ===== Cloud LLM Caller (DeepSeek + Official Zhihu Zhida) =====
async function callCloudLLM(slotOrModel, system, user, maxTokens = 900) {
  const t0 = Date.now();
  const useZhida = slotOrModel === "zhida" || slotOrModel === "zhida-fast-1p5" || slotOrModel === "zhida-thinking-1p5";

  if (useZhida && CFG.zhihuSecret && CFG.enableZhidaModel) {
    const zhModel = slotOrModel === "zhida-thinking-1p5" ? "zhida-thinking-1p5" : "zhida-fast-1p5";
    const r = await httpsRequestJson(
      "https://developer.zhihu.com/v1/chat/completions",
      "POST",
      {
        "Authorization": "Bearer " + CFG.zhihuSecret,
        "X-Request-Timestamp": String(Math.floor(Date.now() / 1000))
      },
      {
        model: zhModel,
        stream: false,
        messages: [
          { role: "system", content: system },
          { role: "user", content: user }
        ]
      },
      50000
    );
    const d = r.data || {};
    const msg = d.choices && d.choices[0] && d.choices[0].message;
    const text = String((msg && (msg.content || msg.reasoning_content)) || "").trim();
    const u = d.usage || {};
    return {
      text,
      model: d.model || zhModel,
      provider: "知乎直答",
      input: u.prompt_tokens || 0,
      output: u.completion_tokens || 0,
      total: u.total_tokens || ((u.prompt_tokens || 0) + (u.completion_tokens || 0)),
      seconds: (Date.now() - t0) / 1000
    };
  }

  if (!CFG.llmApiKey) {
    // Graceful fallback to Zhihu Zhida if only Zhihu Access Secret is configured
    if (CFG.zhihuSecret && CFG.enableZhidaModel) {
      return callCloudLLM("zhida", system, user, maxTokens);
    }
    throw new Error("云端尚未配置大模型 Key");
  }

  let modelId = CFG.llmModelChat;
  if (slotOrModel === "fast") modelId = CFG.llmModelFast;
  else if (slotOrModel === "reasoner") modelId = CFG.llmModelReasoner;
  else if (slotOrModel === "chat") modelId = CFG.llmModelChat;
  else if (slotOrModel && /^[a-zA-Z0-9._:/-]+$/.test(slotOrModel)) modelId = slotOrModel;

  const url = /\/chat\/completions$/i.test(CFG.llmBaseUrl)
    ? CFG.llmBaseUrl
    : (CFG.llmBaseUrl + "/chat/completions");

  const body = {
    model: modelId,
    max_tokens: maxTokens,
    messages: [
      { role: "system", content: system },
      { role: "user", content: user }
    ]
  };
  const r = await httpsRequestJson(url, "POST", { "Authorization": "Bearer " + CFG.llmApiKey }, body, 55000);
  const d = r.data || {};
  const msg = d.choices && d.choices[0] && d.choices[0].message;
  const text = String((msg && msg.content) || "").trim();
  const u = d.usage || {};
  return {
    text,
    model: d.model || modelId,
    provider: "云端大模型",
    input: u.prompt_tokens || 0,
    output: u.completion_tokens || 0,
    total: u.total_tokens || ((u.prompt_tokens || 0) + (u.completion_tokens || 0)),
    seconds: (Date.now() - t0) / 1000
  };
}

// ===== Official Zhihu Search & Hot List API with 30-Min TTL Cache =====
const zhihuCache = new Map();
const CACHE_TTL_MS = 30 * 60 * 1000;

function stripHtmlTags(s) {
  return String(s || "").replace(/<\/?em>/gi, "").replace(/<[^>]+>/g, "").replace(/\s+/g, " ").trim();
}

async function queryZhihuSearch(query, count = 5) {
  const q = String(query || "").trim().slice(0, 60);
  if (!q || !CFG.zhihuSecret) return [];
  const key = "search:" + q + ":" + count;
  const cached = zhihuCache.get(key);
  if (cached && Date.now() - cached.at < CACHE_TTL_MS) return cached.val;

  const u = new URL("https://developer.zhihu.com/api/v1/content/zhihu_search");
  u.searchParams.set("Query", q);
  u.searchParams.set("Count", String(Math.min(10, Math.max(1, count))));

  const r = await httpsRequestJson(u.toString(), "GET", {
    "Authorization": "Bearer " + CFG.zhihuSecret,
    "X-Request-Timestamp": String(Math.floor(Date.now() / 1000)),
    "Content-Type": "application/json"
  }, null, 15000);

  const items = (r.data && r.data.Data && Array.isArray(r.data.Data.Items)) ? r.data.Data.Items : [];
  const clean = items.slice(0, count).map(it => ({
    title: stripHtmlTags(it.Title || "知乎相关内容"),
    type: it.ContentType === "Article" ? "专栏" : "回答",
    author: it.AuthorName || "知乎用户",
    votes: Number(it.VoteUpCount || 0),
    comments: Number(it.CommentCount || 0),
    snippet: stripHtmlTags(it.ContentText || "").slice(0, 120),
    url: it.Url || ("https://www.zhihu.com/search?type=content&q=" + encodeURIComponent(q))
  }));
  zhihuCache.set(key, { at: Date.now(), val: clean });
  return clean;
}

async function queryZhihuHotList(limit = 10) {
  if (!CFG.zhihuSecret) return [];
  const key = "hot:" + limit;
  const cached = zhihuCache.get(key);
  if (cached && Date.now() - cached.at < CACHE_TTL_MS) return cached.val;

  const u = new URL("https://developer.zhihu.com/api/v1/content/hot_list");
  u.searchParams.set("Limit", String(Math.min(20, Math.max(1, limit))));

  const r = await httpsRequestJson(u.toString(), "GET", {
    "Authorization": "Bearer " + CFG.zhihuSecret,
    "X-Request-Timestamp": String(Math.floor(Date.now() / 1000)),
    "Content-Type": "application/json"
  }, null, 15000);

  const items = (r.data && r.data.Data && Array.isArray(r.data.Data.Items)) ? r.data.Data.Items : [];
  const clean = items.slice(0, limit).map(it => ({
    q: stripHtmlTags(it.Title || ""),
    summary: stripHtmlTags(it.Summary || "").slice(0, 120),
    url: it.Url || ""
  })).filter(x => x.q);
  zhihuCache.set(key, { at: Date.now(), val: clean });
  return clean;
}

// ===== Dual Roundtable Room Cleanup (keep last 80 rooms) =====
function makeRoomCode() {
  return "KS-" + String(Math.floor(1000 + Math.random() * 9000));
}
function trimRooms() {
  const keys = Object.keys(store.dualRooms);
  if (keys.length <= 80) return;
  keys.sort((a, b) => (store.dualRooms[a].updatedAt || 0) - (store.dualRooms[b].updatedAt || 0));
  for (let i = 0; i < keys.length - 80; i++) delete store.dualRooms[keys[i]];
}

// ===== Static File Serving with Gzip =====
function serveStatic(req, res, pathname) {
  let rel = pathname === "/" ? "/index.html" : pathname;
  try { rel = decodeURIComponent(rel); } catch (_) { sendJson(res, 400, { error: "Bad path" }); return; }
  const full = path.normalize(path.join(WEB_DIR, rel));
  if (!full.startsWith(WEB_DIR)) { sendJson(res, 403, { error: "Forbidden" }); return; }

  fs.stat(full, (err, st) => {
    if (err || !st.isFile()) {
      res.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" });
      res.end("404 Not Found");
      return;
    }
    const ext = path.extname(full).toLowerCase();
    const mime = MIME[ext] || "application/octet-stream";
    const isVendor = rel.includes("/vendor/");
    const cacheCtrl = isVendor ? "public, max-age=604800" : "no-cache";
    const acceptEnc = String(req.headers["accept-encoding"] || "");
    const compressible = /\.(html|js|css|json|svg|txt)$/i.test(ext);

    if (rel === "/index.html") { store.visits = (store.visits || 0) + 1; persistStore(); }

    if (compressible && acceptEnc.includes("gzip")) {
      res.writeHead(200, { "Content-Type": mime, "Content-Encoding": "gzip", "Cache-Control": cacheCtrl, "Vary": "Accept-Encoding" });
      fs.createReadStream(full).pipe(zlib.createGzip({ level: 6 })).pipe(res);
    } else {
      res.writeHead(200, { "Content-Type": mime, "Content-Length": st.size, "Cache-Control": cacheCtrl });
      fs.createReadStream(full).pipe(res);
    }
  });
}

// ===== HTTP Router =====
const server = http.createServer(async (req, res) => {
  if (req.method === "OPTIONS") {
    res.writeHead(204, {
      "Access-Control-Allow-Origin": "*",
      "Access-Control-Allow-Headers": "Content-Type",
      "Access-Control-Allow-Methods": "GET,POST,OPTIONS"
    });
    res.end();
    return;
  }

  const u = new URL(req.url || "/", `http://${req.headers.host || "localhost"}`);
  const p = u.pathname;
  const ip = getClientIp(req);

  try {
    // Health
    if (req.method === "GET" && p === "/health") {
      return sendJson(res, 200, {
        ok: true,
        cloudAI: !!(CFG.llmApiKey || (CFG.zhihuSecret && CFG.enableZhidaModel)),
        zhihuApi: !!CFG.zhihuSecret,
        oauthEnabled: isOAuthConfigured(),
        oauthLogins: store.oauthLogins || 0,
        repos: store.repos.length,
        rooms: Object.keys(store.dualRooms).length,
        visits: store.visits || 0,
        dailyAiUsed: dailyAiCount,
        uptimeSec: Math.floor(process.uptime())
      });
    }

    // Public Config
    if (req.method === "GET" && p === "/api/config") {
      const hasDeepSeek = !!CFG.llmApiKey;
      const hasZhida = !!(CFG.zhihuSecret && CFG.enableZhidaModel);
      const models = [];
      if (hasDeepSeek) {
        models.push({ id: "cloud-fast", slot: "fast", name: "云端 " + CFG.llmModelFast, modelId: CFG.llmModelFast, specialty: "轻量快响应" });
        models.push({ id: "cloud-reasoner", slot: "reasoner", name: "云端 " + CFG.llmModelReasoner, modelId: CFG.llmModelReasoner, specialty: "深度推理" });
      }
      if (hasZhida) {
        models.push({ id: "cloud-zhida", slot: "zhida", name: "知乎直答 Zhida", modelId: "zhida-fast-1p5", specialty: "知乎语境表达" });
      } else if (hasDeepSeek) {
        models.push({ id: "cloud-chat", slot: "chat", name: "云端 " + CFG.llmModelChat + "（编辑）", modelId: CFG.llmModelChat, specialty: "通用表达" });
      }
      const sess = getActiveSession(req);
      return sendJson(res, 200, {
        ok: true,
        cloudMode: true,
        hasCloudAI: hasDeepSeek || hasZhida,
        hasZhihuApi: !!CFG.zhihuSecret,
        hasZhihuOAuth: isOAuthConfigured(),
        loggedIn: !!sess,
        user: sess ? sess.user : null,
        hasZhida,
        primaryLabel: hasDeepSeek ? CFG.llmModelChat : (hasZhida ? "知乎直答 Zhida" : "本机演示"),
        models,
        stats: {
          repos: store.repos.length,
          rooms: Object.keys(store.dualRooms).length,
          visits: store.visits || 0,
          oauthLogins: store.oauthLogins || 0
        }
      });
    }

    // ===== Zhihu Hackathon OAuth Routes (Optional Login, Never Blocks Guest Experience) =====
    if (req.method === "GET" && p === "/api/auth/zhihu/login") {
      if (!isOAuthConfigured()) {
        res.writeHead(302, { Location: "/?oauth_err=not_configured" });
        res.end();
        return;
      }
      // Prune stale intents older than 10 minutes
      const now = Date.now();
      for (const [k, v] of oauthIntents.entries()) {
        if (now - v.createdAt > 10 * 60 * 1000) oauthIntents.delete(k);
      }
      const intentId = crypto.randomBytes(18).toString("hex");
      oauthIntents.set(intentId, { createdAt: now });

      const authUrl = new URL(CFG.zhihuOAuthAuthorizeUrl);
      authUrl.searchParams.set("redirect_uri", CFG.zhihuOAuthRedirectUri);
      authUrl.searchParams.set("app_id", CFG.zhihuOAuthAppId);
      authUrl.searchParams.set("response_type", "code");
      authUrl.searchParams.set("state", intentId);

      res.writeHead(302, {
        Location: authUrl.toString(),
        "Cache-Control": "no-store",
        "Set-Cookie": makeCookie("ks_oauth_intent", intentId, { maxAge: 600, secure: isSecureReq(req) })
      });
      res.end();
      return;
    }

    if (req.method === "GET" && p === "/api/auth/zhihu/callback") {
      const secure = isSecureReq(req);
      const clearIntent = makeCookie("ks_oauth_intent", "", { maxAge: 0, secure });
      if (!isOAuthConfigured()) {
        res.writeHead(302, { Location: "/?oauth_err=not_configured", "Set-Cookie": clearIntent });
        res.end();
        return;
      }
      const cookies = parseCookies(req);
      const intentId = cookies.ks_oauth_intent || "";
      const intentRec = intentId ? oauthIntents.get(intentId) : null;
      if (intentId) oauthIntents.delete(intentId);

      if (!intentRec || Date.now() - intentRec.createdAt > 10 * 60 * 1000) {
        res.writeHead(302, { Location: "/?oauth_err=invalid_intent", "Set-Cookie": clearIntent });
        res.end();
        return;
      }
      const returnedState = (u.searchParams.get("state") || "").trim();
      if (returnedState && returnedState !== intentId) {
        res.writeHead(302, { Location: "/?oauth_err=state_mismatch", "Set-Cookie": clearIntent });
        res.end();
        return;
      }

      // Zhihu live callback uses authorization_code (also accept code as fallback)
      const code = (u.searchParams.get("authorization_code") || u.searchParams.get("code") || "").trim();
      if (!code) {
        res.writeHead(302, { Location: "/?oauth_err=cancelled", "Set-Cookie": clearIntent });
        res.end();
        return;
      }

      try {
        const tokenResp = await httpsRequestForm(CFG.zhihuOAuthTokenUrl, {}, {
          app_id: CFG.zhihuOAuthAppId,
          app_key: CFG.zhihuOAuthAppKey,
          grant_type: "authorization_code",
          redirect_uri: CFG.zhihuOAuthRedirectUri,
          code
        });
        const tok = extractOAuthToken(tokenResp);
        if (!tok) {
          console.warn("[oauth] token exchange failed, status:", tokenResp.status);
          res.writeHead(302, { Location: "/?oauth_err=token_failed", "Set-Cookie": clearIntent });
          res.end();
          return;
        }

        const userResp = await httpsGetRaw(CFG.zhihuOAuthUserUrl, {
          "Authorization": "Bearer " + tok.accessToken
        });
        const user = extractOAuthUser(userResp);
        if (!user) {
          console.warn("[oauth] user profile fetch failed, status:", userResp.status);
          res.writeHead(302, { Location: "/?oauth_err=profile_failed", "Set-Cookie": clearIntent });
          res.end();
          return;
        }

        const sid = crypto.randomBytes(24).toString("hex");
        oauthSessions.set(sid, {
          accessToken: tok.accessToken,
          expiresAt: Date.now() + tok.expiresIn * 1000,
          user
        });
        // Cap concurrent in-memory sessions cleanly
        if (oauthSessions.size > 500) {
          const oldest = oauthSessions.keys().next().value;
          if (oldest) oauthSessions.delete(oldest);
        }
        store.oauthLogins = (store.oauthLogins || 0) + 1;
        persistStore();

        const sidCookie = makeCookie("ks_sid", sid, { maxAge: tok.expiresIn, secure });
        res.writeHead(302, {
          Location: "/?oauth=ok",
          "Cache-Control": "no-store",
          "Set-Cookie": [clearIntent, sidCookie]
        });
        res.end();
        return;
      } catch (err) {
        console.warn("[oauth] callback error:", err.message);
        res.writeHead(302, { Location: "/?oauth_err=upstream_error", "Set-Cookie": clearIntent });
        res.end();
        return;
      }
    }

    if (req.method === "GET" && p === "/api/auth/me") {
      const sess = getActiveSession(req);
      return sendJson(res, 200, {
        ok: true,
        oauthEnabled: isOAuthConfigured(),
        loggedIn: !!sess,
        user: sess ? sess.user : null,
        expiresAt: sess ? sess.expiresAt : null
      });
    }

    if (req.method === "POST" && p === "/api/auth/logout") {
      const cookies = parseCookies(req);
      if (cookies.ks_sid) oauthSessions.delete(cookies.ks_sid);
      const clearSid = makeCookie("ks_sid", "", { maxAge: 0, secure: isSecureReq(req) });
      return sendJson(res, 200, { ok: true }, { "Set-Cookie": clearSid });
    }

    if (req.method === "GET" && p === "/api/zhihu/my-contents") {
      const sess = getActiveSession(req);
      if (!sess) {
        return sendJson(res, 401, { ok: false, reauth: true, error: "请先用知乎账号登录，或授权已过期请重新登录。" });
      }
      if (!CFG.zhihuSecret) {
        return sendJson(res, 503, { ok: false, error: "服务端未配置知乎开放平台 Access Secret。" });
      }
      const cu = new URL(CFG.zhihuUserContentsUrl);
      cu.searchParams.set("ContentType", "all");
      cu.searchParams.set("Limit", "10");
      cu.searchParams.set("SortField", "ts");
      cu.searchParams.set("SortOrder", "desc");

      const r = await httpsGetRaw(cu.toString(), {
        "Authorization": "Bearer " + CFG.zhihuSecret,
        "X-OAuth-Token": sess.accessToken,
        "X-Request-Timestamp": String(Math.floor(Date.now() / 1000)),
        "Content-Type": "application/json"
      }, 15000);

      // Strictly stop & require reauth on auth failures; NEVER fall back to Access Secret owner
      if (r.status === 401 || r.status === 403 || (r.data && r.data.Status && r.data.Status !== 0 && /auth|token|expired|unauthor/i.test(String(r.data.Message || "")))) {
        oauthSessions.delete(sess.sid);
        const clearSid = makeCookie("ks_sid", "", { maxAge: 0, secure: isSecureReq(req) });
        return sendJson(res, 401, { ok: false, reauth: true, error: "知乎授权令牌已失效，请重新登录知乎账号。" }, { "Set-Cookie": clearSid });
      }
      if (r.status < 200 || r.status >= 300 || !r.data) {
        return sendJson(res, 502, { ok: false, error: "拉取知乎个人创作列表失败（上游暂不可用）" });
      }
      const rawItems = (r.data.Data && Array.isArray(r.data.Data.Items)) ? r.data.Data.Items : [];
      const typeMap = { answer: "回答", article: "专栏", pin: "想法", question: "提问", zvideo: "视频" };
      const items = rawItems.slice(0, 10).map(it => ({
        title: stripHtmlTags(it.Title || "知乎创作"),
        type: typeMap[String(it.ContentType || "").toLowerCase()] || "创作",
        summary: stripHtmlTags(it.Summary || "").slice(0, 260),
        url: it.Url || "",
        likes: Number(it.LikeCount || 0),
        comments: Number(it.CommentCount || 0)
      }));
      return sendJson(res, 200, { ok: true, items });
    }

    // Unified Cloud AI Chat
    if (req.method === "POST" && p === "/api/ai/chat") {
      const body = await readJsonBody(req);
      const userText = String(body.user || "").trim();
      const system = String(body.system || "你是《陪你看山》AI 伙伴，回答克制、真诚、有帮助。").trim();
      if (!userText) return sendJson(res, 400, { ok: false, error: "消息不能为空" });
      if (CRISIS_RE.test(userText)) {
        return sendJson(res, 200, { ok: true, safety: true, text: CRISIS_REPLY, model: "safety-guard", seconds: 0.01 });
      }
      const q = checkAiQuota(ip);
      if (!q.ok) return sendJson(res, 429, { ok: false, error: q.reason });
      const r = await callCloudLLM(body.slot || "chat", system, userText, Math.min(1600, Number(body.maxTokens || 700)));
      return sendJson(res, 200, Object.assign({ ok: true }, r));
    }

    // Specialized Cloud Review (5-Mountain Real LLM + Real Zhihu Search!)
    if (req.method === "POST" && p === "/api/ai/review") {
      const body = await readJsonBody(req);
      const draft = String(body.draft || "").trim().slice(0, 3500);
      if (!draft) return sendJson(res, 400, { ok: false, error: "请先输入草稿" });
      const q = checkAiQuota(ip);
      if (!q.ok) return sendJson(res, 429, { ok: false, error: q.reason });

      const sysPrompt =
        "你是知乎发布前围读桌，包含五座看山：温·温柔（接住情绪与读者进入感）、陈·考据（挑绝对化结论与证据边界）、阿柚·傲娇（以「……」开头，拆冗长或逻辑跳跃并给改法）、小满·亲历（看具体体感与细节转折）、大鹏·行动（看结尾五分钟可执行动作）。" +
        "严格输出纯 JSON，不要任何 Markdown 代码块或多余文字：" +
        '{"reviews":[{"name":"温 · 温柔","quote":"从用户原文精确摘取的完整短句","comment":"点评1-2句"}],"edits":[{"original":"必须与用户草稿逐字一致的原句","revision":"更稳妥自然的改写句","reason":"一句话理由"}],"query":"适合在知乎搜索对照真实讨论的2-4个关键词","risk":"击穿风险简评(8字内)","hook":"记忆点简评(8字内)","warmth":"表达温度简评(8字内)"}。' +
        "reviews 必须包含五座山全部 5 条；edits 给 2-3 条且 original 必须能在草稿原文中被 indexOf 精确匹配到。";

      const r = await callCloudLLM("chat", sysPrompt, draft, 1600);
      const sIdx = r.text.indexOf("{");
      const eIdx = r.text.lastIndexOf("}");
      if (sIdx < 0 || eIdx <= sIdx) throw new Error("模型返回格式异常");
      const parsed = JSON.parse(r.text.slice(sIdx, eIdx + 1));
      if (!Array.isArray(parsed.reviews) || !parsed.reviews.length) throw new Error("围读结果为空");

      // Simultaneously fetch real Zhihu answers using official zhihu_search API!
      let zhihuItems = [];
      try {
        zhihuItems = await queryZhihuSearch(parsed.query || draft.slice(0, 22), 4);
      } catch (zErr) {
        console.warn("[zhihu_search] skipped:", zErr.message);
      }

      return sendJson(res, 200, {
        ok: true,
        model: r.model,
        provider: r.provider,
        seconds: r.seconds,
        result: {
          reviews: parsed.reviews,
          edits: Array.isArray(parsed.edits) ? parsed.edits : [],
          query: parsed.query || draft.slice(0, 18),
          risk: parsed.risk || "已评估",
          hook: parsed.hook || "已评估",
          warmth: parsed.warmth || "已评估"
        },
        zhihuItems
      });
    }

    // Real Zhihu Search Proxy
    if (req.method === "GET" && p === "/api/zhihu/search") {
      const qStr = (u.searchParams.get("q") || "").trim();
      const count = Number(u.searchParams.get("count") || 5);
      if (!qStr) return sendJson(res, 400, { ok: false, error: "缺少搜索关键词" });
      if (!CFG.zhihuSecret) return sendJson(res, 200, { ok: true, live: false, items: [] });
      const items = await queryZhihuSearch(qStr, count);
      return sendJson(res, 200, { ok: true, live: true, items });
    }

    // Real Zhihu Hot List Proxy
    if (req.method === "GET" && p === "/api/zhihu/hot") {
      if (!CFG.zhihuSecret) return sendJson(res, 200, { ok: true, live: false, items: [] });
      const items = await queryZhihuHotList(8);
      return sendJson(res, 200, { ok: true, live: true, items });
    }

    // ===== Cloud-Persisted Idea Open-Source Community =====
    if (req.method === "GET" && p === "/api/repos") {
      return sendJson(res, 200, { ok: true, repos: store.repos });
    }

    if (req.method === "POST" && p === "/api/repos") {
      const body = await readJsonBody(req);
      const title = String(body.title || "").trim().slice(0, 80);
      const readme = String(body.readme || "").trim().slice(0, 6000);
      if (!title || !readme) return sendJson(res, 400, { ok: false, error: "标题和创意说明不能为空" });
      const author = resolveAuthorName(req, body.author, "云端共创者");
      const forkSrc = body.forkedFromId ? store.repos.find(x => x.id === body.forkedFromId) : null;
      const repo = {
        id: "r-" + Date.now() + "-" + crypto.randomBytes(2).toString("hex"),
        title,
        author,
        tags: Array.isArray(body.tags) ? body.tags.slice(0, 6).map(x => String(x).slice(0, 16)) : ["开源创意"],
        license: String(body.license || "CC-BY 署名开源（自由复用）").slice(0, 40),
        version: "v1.0",
        stars: 1,
        starred: false,
        owned: false,
        forkedFromId: forkSrc ? forkSrc.id : "",
        forkedFromLabel: forkSrc ? `${forkSrc.author} / ${forkSrc.title}` : "",
        readme,
        contributors: forkSrc ? [forkSrc.author + "（原作者）", author] : [author],
        commits: [{ v: "v1.0", by: author, msg: forkSrc ? `从「${forkSrc.title}」Fork 派生` : "初始化开源创意仓库", at: nowStr() }],
        issues: [],
        prs: []
      };
      store.repos.unshift(repo);
      if (store.repos.length > 100) store.repos = store.repos.slice(0, 100);
      persistStore();
      return sendJson(res, 200, { ok: true, repo, repos: store.repos });
    }

    const repoMatch = p.match(/^\/api\/repos\/([^/]+)\/(star|commit|issues|prs)(?:\/(\d+)\/(reply|resolve|merge|close))?$/);
    if (req.method === "POST" && repoMatch) {
      const [, repoId, action, itemNumStr, subAction] = repoMatch;
      const repo = store.repos.find(x => x.id === repoId);
      if (!repo) return sendJson(res, 404, { ok: false, error: "仓库不存在" });
      const body = await readJsonBody(req);

      if (action === "star") {
        const delta = body.delta === -1 ? -1 : 1;
        repo.stars = Math.max(0, Number(repo.stars || 0) + delta);
        persistStore();
        return sendJson(res, 200, { ok: true, repo });
      }
      if (action === "commit") {
        const newReadme = String(body.readme || "").trim().slice(0, 6000);
        const msg = String(body.msg || "更新创意说明").trim().slice(0, 120);
        const by = resolveAuthorName(req, body.by, "共创者");
        if (newReadme) repo.readme = newReadme;
        repo.version = nextVer(repo.version);
        if (!repo.contributors.includes(by)) repo.contributors.push(by);
        repo.commits.unshift({ v: repo.version, by, msg, at: nowStr() });
        persistStore();
        return sendJson(res, 200, { ok: true, repo });
      }
      if (action === "issues" && !subAction) {
        const n = repo.issues.length ? Math.max(...repo.issues.map(x => x.num)) + 1 : 1;
        if (body.aiCritique) {
          const roleName = String(body.roleName || "陈");
          const roleJob = String(body.roleJob || "考据");
          const rolePersona = String(body.rolePersona || "严谨犀利，对事不对人");
          const q = checkAiQuota(ip);
          let title = "冷启动与落地闭环还需要补强";
          let tag = "可行性质疑";
          let issueBody = "想法本身有温度，但第一批真实用户从哪来、如何验证留存，建议补充一个 48 小时最小测试动作。";
          if (q.ok && (CFG.llmApiKey || CFG.zhihuSecret)) {
            try {
              const r = await callCloudLLM(
                "fast",
                `你是《陪你看山》的「${roleName}·${roleJob}」（${rolePersona}）。你要在 Idea 开源社区给一个创意仓库提一条精准有建设性的 Issue（挑刺或场景补充）。只返回纯 JSON：{"title":"18字内犀利提问","tag":"可行性质疑|场景补充|商业与落地 选一","body":"60-110字具体质疑与改进方向"}。`,
                `创意标题：${repo.title}\n\n${repo.readme}`,
                360
              );
              const s = r.text.indexOf("{"), e = r.text.lastIndexOf("}");
              if (s >= 0 && e > s) {
                const j = JSON.parse(r.text.slice(s, e + 1));
                if (j.title) title = String(j.title).slice(0, 48);
                if (j.tag) tag = String(j.tag).slice(0, 12);
                if (j.body) issueBody = String(j.body).slice(0, 400);
              }
            } catch (err) {
              console.warn("[aiCritique] fallback:", err.message);
            }
          }
          const issue = { num: n, title, tag, author: `@${roleName}·${roleJob} (AI)`, body: issueBody, at: nowStr(), resolved: false, replies: [] };
          repo.issues.unshift(issue);
          persistStore();
          return sendJson(res, 200, { ok: true, issue, repo });
        }
        const title = String(body.title || "").trim().slice(0, 80);
        const ib = String(body.body || "").trim().slice(0, 1200);
        if (!title || !ib) return sendJson(res, 400, { ok: false, error: "标题与内容不能为空" });
        const author = resolveAuthorName(req, body.author, "知乎访客");
        const issue = { num: n, title, tag: String(body.tag || "可行性质疑").slice(0, 16), author, body: ib, at: nowStr(), resolved: false, replies: [] };
        repo.issues.unshift(issue);
        persistStore();
        return sendJson(res, 200, { ok: true, issue, repo });
      }
      if (action === "issues" && subAction === "reply") {
        const issue = repo.issues.find(x => x.num === Number(itemNumStr));
        if (!issue) return sendJson(res, 404, { ok: false, error: "讨论不存在" });
        const text = String(body.body || "").trim().slice(0, 600);
        if (!text) return sendJson(res, 400, { ok: false, error: "回复不能为空" });
        const by = resolveAuthorName(req, body.author, "知乎访客");
        issue.replies.push(`${by}（${nowStr()}）：${text}`);
        persistStore();
        return sendJson(res, 200, { ok: true, repo });
      }
      if (action === "issues" && subAction === "resolve") {
        const issue = repo.issues.find(x => x.num === Number(itemNumStr));
        if (!issue) return sendJson(res, 404, { ok: false, error: "讨论不存在" });
        issue.resolved = !issue.resolved;
        persistStore();
        return sendJson(res, 200, { ok: true, repo });
      }
      if (action === "prs" && !subAction) {
        const title = String(body.title || "").trim().slice(0, 80);
        const addition = String(body.addition || "").trim().slice(0, 2000);
        if (!title || !addition) return sendJson(res, 400, { ok: false, error: "提案标题与内容不能为空" });
        const n = repo.prs.length ? Math.max(...repo.prs.map(x => x.num)) + 1 : 1;
        const author = resolveAuthorName(req, body.author, "共创队友");
        const pr = { num: n, title, author, summary: String(body.summary || "完善落地细节").slice(0, 140), addition, at: nowStr(), status: "待合并" };
        repo.prs.unshift(pr);
        persistStore();
        return sendJson(res, 200, { ok: true, pr, repo });
      }
      if (action === "prs" && (subAction === "merge" || subAction === "close")) {
        const pr = repo.prs.find(x => x.num === Number(itemNumStr));
        if (!pr) return sendJson(res, 404, { ok: false, error: "提案不存在" });
        if (subAction === "merge" && pr.status === "待合并") {
          pr.status = "已合并";
          repo.version = nextVer(repo.version);
          repo.readme += `\n\n## 共创补充：${pr.title}（来自 ${pr.author} · PR #${pr.num}）\n${pr.addition}`;
          if (!repo.contributors.includes(pr.author)) repo.contributors.push(pr.author);
          repo.commits.unshift({ v: repo.version, by: pr.author, msg: `合并 PR #${pr.num}：${pr.title}`, at: nowStr() });
        } else if (subAction === "close") {
          pr.status = "已关闭";
        }
        persistStore();
        return sendJson(res, 200, { ok: true, repo });
      }
    }

    // ===== Real Cloud Stranger Random Matchmaking & Dual Roundtable =====
    const MATCH_WAIT_TTL = 5 * 60 * 1000;
    const activeWaitingRooms = (excludeClientId) => {
      const now = Date.now();
      return Object.values(store.dualRooms)
        .filter(r => r && r.mode === "human" && r.stage === 1 && !r.cancelled && (now - (r.updatedAt || 0)) < MATCH_WAIT_TTL)
        .filter(r => !excludeClientId || r.creatorClientId !== excludeClientId)
        .sort((a, b) => (a.createdAt || a.updatedAt || 0) - (b.createdAt || b.updatedAt || 0));
    };

    if (req.method === "POST" && p === "/api/dual-rooms/match") {
      const body = await readJsonBody(req);
      const topic = String(body.topic || "今晚有点睡不着，想找人随便聊聊").trim().slice(0, 120);
      const hostName = String(body.hostName || "温").trim().slice(0, 12);
      const clientId = String(body.clientId || "").trim().slice(0, 64) || ("anon-" + crypto.randomBytes(4).toString("hex"));

      // 1. Check if another real stranger is currently waiting in the matchmaking pool
      const candidates = activeWaitingRooms(clientId);
      if (candidates.length > 0) {
        const room = candidates[0];
        room.stage = 2;
        room.mode = "human";
        room.topicB = topic;
        room.partnerClientId = clientId;
        room.participants = ["匿名旅人 A", "匿名旅人 B"];
        room.messages.push({
          who: `${room.hostName}（主持人）`,
          kind: "host",
          text: `已随机匹配到一位此刻同样想找人聊天的匿名陌生人！\n· 旅人 A 今晚想聊：「${room.topic}」\n· 旅人 B 今晚想聊：「${topic}」\n两位先互相打个招呼、挑一个具体的小片段聊起吧，聊顺了我就自动退到幕后，把空间留给你们。`,
          at: nowStr()
        });
        room.updatedAt = Date.now();
        persistStore();
        return sendJson(res, 200, { ok: true, matched: true, seat: "B", room, waitingCount: Math.max(0, candidates.length - 1) });
      }

      // 2. Otherwise enqueue this stranger into the live matchmaking pool
      // Cancel any previous stale waiting room from the same clientId
      Object.values(store.dualRooms).forEach(r => {
        if (r && r.stage === 1 && r.creatorClientId === clientId) r.cancelled = true;
      });
      const code = makeRoomCode();
      const nowTs = Date.now();
      const room = {
        code,
        topic,
        topicB: "",
        hostName,
        mode: "human",
        stage: 1, // 1 waiting random match, 2 host opening, 3 host stepped back, 4 closed
        hostPresent: true,
        cancelled: false,
        creatorClientId: clientId,
        participants: ["匿名旅人 A"],
        humanTurns: 0,
        createdAt: nowTs,
        updatedAt: nowTs,
        messages: [
          {
            who: `${hostName}（主持人）`,
            kind: "host",
            text: `你已进入「深夜随机匹配池」（匿名议题：「${topic}」）。正在寻找此刻同样想找人聊天的陌生人，一旦匹配成功会立刻为你开桌；若当前暂无其他真人在线，你也可以随时点下方按钮，先请一位真 AI 匿名知乎同伴入座。`,
            at: nowStr()
          }
        ],
        summary: ""
      };
      store.dualRooms[code] = room;
      trimRooms();
      persistStore();
      return sendJson(res, 200, { ok: true, matched: false, seat: "A", room, waitingCount: activeWaitingRooms().length });
    }

    if (req.method === "POST" && p === "/api/dual-rooms") {
      const body = await readJsonBody(req);
      const topic = String(body.topic || "今晚有点睡不着，想找人随便聊聊").trim().slice(0, 120);
      const hostName = String(body.hostName || "温").trim().slice(0, 12);
      const mode = body.mode === "ai-peer" ? "ai-peer" : "human";
      const code = makeRoomCode();
      const nowTs = Date.now();
      const room = {
        code,
        topic,
        topicB: "",
        hostName,
        mode,
        stage: mode === "ai-peer" ? 2 : 1, // 1 waiting partner, 2 host opening, 3 host stepped back, 4 closed
        hostPresent: true,
        cancelled: false,
        participants: mode === "ai-peer" ? ["匿名旅人 A", "匿名知乎同伴 B (真AI补位)"] : ["匿名旅人 A"],
        humanTurns: 0,
        createdAt: nowTs,
        updatedAt: nowTs,
        messages: [
          {
            who: `${hostName}（主持人）`,
            kind: "host",
            text: mode === "ai-peer"
              ? `两位已经围绕匿名议题「${topic}」入座了。先各自挑一个最具体的时刻说说吧，聊顺了我就退到幕后把空间留给你们。`
              : `你已进入「深夜随机匹配池」（议题：「${topic}」）。正在寻找此刻同样想找人聊天的匿名陌生人，也可直接点下方按钮匹配一位真 AI 匿名知乎同伴立刻开聊。`,
            at: nowStr()
          }
        ],
        summary: ""
      };
      store.dualRooms[code] = room;
      trimRooms();
      persistStore();
      return sendJson(res, 200, { ok: true, room });
    }

    const roomGet = p.match(/^\/api\/dual-rooms\/(KS-\d{4})$/);
    if (req.method === "GET" && roomGet) {
      const room = store.dualRooms[roomGet[1]];
      if (!room) return sendJson(res, 404, { ok: false, error: "未找到该圆桌，请重新开始匹配" });
      if (room.stage === 1 && !room.cancelled) {
        room.updatedAt = Date.now();
      }
      return sendJson(res, 200, { ok: true, room, waitingCount: activeWaitingRooms().length });
    }

    const roomAct = p.match(/^\/api\/dual-rooms\/(KS-\d{4})\/(join|ai-join|cancel|message|host|close)$/);
    if (req.method === "POST" && roomAct) {
      const [, code, act] = roomAct;
      const room = store.dualRooms[code];
      if (!room) return sendJson(res, 404, { ok: false, error: "圆桌不存在" });
      const body = await readJsonBody(req);

      if (act === "cancel") {
        if (room.stage === 1) {
          room.cancelled = true;
          room.updatedAt = Date.now();
          persistStore();
        }
        return sendJson(res, 200, { ok: true });
      }

      if (act === "join") {
        if (!room.participants.some(x => x.includes("B"))) {
          room.participants.push("匿名旅人 B");
          room.mode = "human";
          room.stage = 2;
          room.messages.push({ who: `${room.hostName}（主持人）`, kind: "host", text: `匿名旅人 B 已随机匹配入座！围绕「${room.topic}」，两位先各说一个具体经历吧。`, at: nowStr() });
        }
        room.updatedAt = Date.now();
        persistStore();
        return sendJson(res, 200, { ok: true, room });
      }

      if (act === "ai-join") {
        room.mode = "ai-peer";
        room.stage = 2;
        if (!room.participants.some(x => x.includes("B"))) room.participants.push("匿名知乎同伴 B (真AI补位)");
        room.messages.push({ who: `${room.hostName}（主持人）`, kind: "host", text: `一位有过相似经历的匿名知乎伙伴已入座。你们聊开后我会主动退到幕后，需要时再叫我回来。`, at: nowStr() });
        room.updatedAt = Date.now();
        persistStore();
        return sendJson(res, 200, { ok: true, room });
      }

      if (act === "message") {
        const text = String(body.text || "").trim().slice(0, 600);
        const seatTag = body.seat === "B" ? "B" : "A";
        const roleTag = seatTag === "B" ? "匿名旅人 B" : "匿名旅人 A";
        if (!text) return sendJson(res, 400, { ok: false, error: "发言不能为空" });
        room.messages.push({ who: roleTag, seat: seatTag, kind: seatTag === "A" ? "me" : "peer", text, at: nowStr() });

        if (CRISIS_RE.test(text)) {
          room.messages.push({ who: "心理安全护栏", kind: "safety", text: CRISIS_REPLY, at: nowStr() });
          room.updatedAt = Date.now();
          persistStore();
          return sendJson(res, 200, { ok: true, room });
        }

        room.humanTurns = (room.humanTurns || 0) + 1;

        // If AI peer mode, call real LLM for an empathetic, grounded Zhihu peer response!
        if (room.mode === "ai-peer") {
          const q = checkAiQuota(ip);
          let peerReply = "听你这么说太有共鸣了。我之前卡在类似节点时，也是先挑出一个明天五分钟就能核实的小动作，才慢慢松下来。你现在最卡的那一步是什么？";
          if (q.ok && (CFG.llmApiKey || CFG.zhihuSecret)) {
            try {
              const hist = room.messages.slice(-6).map(m => `${m.who}：${m.text}`).join("\n");
              const r = await callCloudLLM(
                "fast",
                `你是一位深夜在知乎双人圆桌偶遇的真实匿名知乎用户（同伴 B），不是客服也不是导师。议题是「${room.topic}」。请用真诚、平等、有具体生活体感、不敷衍不说教的口吻回复 2-3 句中文，自然接住对方的话并分享一点自己的真实经历或追问。`,
                hist,
                260
              );
              if (r.text) peerReply = r.text;
            } catch (err) {
              console.warn("[dual peer ai] fallback:", err.message);
            }
          }
          room.messages.push({ who: "匿名知乎同伴 B", kind: "peer", text: peerReply, at: nowStr() });
        }

        // Core Product Philosophy: Host steps back once real conversation flows!
        if (room.hostPresent && room.stage === 2 && room.humanTurns >= 1) {
          room.hostPresent = false;
          room.stage = 3;
          room.messages.push({
            who: `${room.hostName}（主持人 · 已退场）`,
            kind: "host",
            text: "你们已经聊到一起了，我先退到幕后把空间留给你们。需要总结或散桌时点「请看山回来」就行。",
            at: nowStr()
          });
        }
        room.updatedAt = Date.now();
        persistStore();
        return sendJson(res, 200, { ok: true, room });
      }

      if (act === "host") {
        room.hostPresent = true;
        room.messages.push({
          who: `${room.hostName}（主持人 · 回来）`,
          kind: "host",
          text: "我回来了。散桌前要不要一起整理一份纪要，带走一个明天五分钟就能试的小动作？",
          at: nowStr()
        });
        room.updatedAt = Date.now();
        persistStore();
        return sendJson(res, 200, { ok: true, room });
      }

      if (act === "close") {
        room.stage = 4;
        room.hostPresent = true;
        let followUp = `围绕「${room.topic.slice(0, 24)}」，明天先完成一个五分钟小动作。`;
        const q = checkAiQuota(ip);
        if (q.ok && (CFG.llmApiKey || CFG.zhihuSecret)) {
          try {
            const hist = room.messages.slice(-8).map(m => `${m.who}：${m.text}`).join("\n");
            const r = await callCloudLLM(
              "fast",
              "你是《陪你看山》深夜圆桌主持人。请根据对话生成一句不超过35字的「明天五分钟就能试的下一步小动作」，只输出这一句话。",
              hist,
              120
            );
            if (r.text) followUp = r.text.replace(/^["「]|["」]$/g, "").slice(0, 60);
          } catch (_) {}
        }
        room.summary = followUp;
        room.messages.push({ who: "【深夜圆桌纪要】", kind: "host", text: `议题：${room.topic}\n建议下一步：${followUp}`, at: nowStr() });
        room.updatedAt = Date.now();
        persistStore();
        return sendJson(res, 200, { ok: true, room });
      }
    }

    // ===== Drifting Envelopes (漂流信封 · AI Semantic Analysis & Mutual Exchange) =====
    function heuristicAnalyzeAndMatch(content, candidates) {
      const kwGroups = [
        { mood: "职场落差与自我怀疑", themes: ["实习", "职场", "工作"], re: /实习|工作|同事|主管|加班|面试|职业|简历|公司|跳槽|表格/ },
        { mood: "表达顾虑与创作焦虑", themes: ["写作", "知乎", "表达"], re: /知乎|草稿|写作|回答|评论|发布|被怼|表达|文章/ },
        { mood: "深夜内耗与情绪安放", themes: ["失眠", "深夜", "内耗"], re: /失眠|睡不着|凌晨|深夜|焦虑|内耗|孤独|情绪|难过|累/ },
        { mood: "独立创作与方向探索", themes: ["创意", "产品", "开发"], re: /点子|创意|产品|代码|黑客松|项目|开源|开发|创业|AI/ }
      ];
      const hit = kwGroups.find(g => g.re.test(content)) || { mood: "夜色心事与真诚倾诉", themes: ["倾诉", "成长", "深夜"] };
      let best = candidates[0] || null;
      let bestScore = -1;
      for (const c of candidates) {
        let score = c.isSeed ? 0 : 4; // prioritize real waiting strangers!
        for (const t of hit.themes) {
          if ((c.content || "").includes(t) || (c.themes || []).includes(t)) score += 3;
        }
        for (const ch of new Set(content.replace(/[^\u4e00-\u9fa5]/g, ""))) {
          if ((c.content || "").includes(ch)) score += 0.08;
        }
        if (score > bestScore) { bestScore = score; best = c; }
      }
      const reason = best
        ? `两封信在「${hit.mood}」与当下心境上高度同频，看山决定把你们的信封交换给彼此。`
        : "这封信已封缄投入云端漂流瓶池，等待下一位同频有缘人与你交换。";
      return {
        mood: hit.mood,
        themes: hit.themes,
        summary: content.slice(0, 28) + (content.length > 28 ? "…" : ""),
        bestMatchId: best ? best.id : "",
        matchReason: reason
      };
    }

    function hydrateEnvelope(env) {
      if (!env) return null;
      const partner = env.matchedWithId ? store.envelopes.find(x => x.id === env.matchedWithId) : null;
      return {
        id: env.id,
        alias: env.alias,
        content: env.content,
        mood: env.mood,
        themes: env.themes || [],
        summary: env.summary || "",
        at: env.at,
        matchedWithId: env.matchedWithId || "",
        matchReason: env.matchReason || "",
        replies: env.replies || [],
        partner: partner ? {
          id: partner.id,
          alias: partner.alias,
          content: partner.content,
          mood: partner.mood,
          themes: partner.themes || [],
          at: partner.at,
          isSeed: !!partner.isSeed,
          replies: partner.replies || []
        } : null
      };
    }

    if (req.method === "GET" && p === "/api/envelopes") {
      const cid = String(u.searchParams.get("clientId") || "").trim().slice(0, 64);
      const mine = cid
        ? store.envelopes.filter(e => e.clientId === cid).sort((a, b) => (b.createdAt || 0) - (a.createdAt || 0)).map(hydrateEnvelope)
        : [];
      return sendJson(res, 200, {
        ok: true,
        poolCount: store.envelopes.length,
        myEnvelopes: mine
      });
    }

    if (req.method === "POST" && p === "/api/envelopes") {
      const body = await readJsonBody(req);
      const content = String(body.content || "").trim().slice(0, 1200);
      const clientId = String(body.clientId || "").trim().slice(0, 64) || ("env-u-" + crypto.randomBytes(4).toString("hex"));
      const alias = String(body.alias || "").trim().slice(0, 24) || "匿名寄信人";
      if (content.length < 6) return sendJson(res, 400, { ok: false, error: "信件内容至少写 6 个字吧，让 AI 能读懂你的心境。" });
      if (CRISIS_RE.test(content)) {
        return sendJson(res, 200, { ok: true, safety: true, text: CRISIS_REPLY });
      }

      // Candidate selection: 1) Real unmatched strangers from other clients first, 2) Other real envelopes, 3) Seed envelopes
      const unmatchedReal = store.envelopes.filter(e => !e.isSeed && e.clientId !== clientId && !e.matchedWithId);
      const otherPool = store.envelopes.filter(e => e.clientId !== clientId && !unmatchedReal.includes(e));
      const candidates = [...unmatchedReal, ...otherPool].slice(0, 12);

      let analysis = heuristicAnalyzeAndMatch(content, candidates);
      let aiPowered = false;

      const q = checkAiQuota(ip);
      if (q.ok && (CFG.llmApiKey || CFG.zhihuSecret) && candidates.length > 0) {
        try {
          const candDesc = candidates.map(c =>
            `[ID:${c.id}${c.isSeed ? "" : " | 真实等待换信"} | 笔名:${c.alias}] ${c.content.slice(0, 160)}`
          ).join("\n");
          const sysPrompt =
            "你是《陪你看山》的「漂流信封」AI 语义配对官。你的任务是深度阅读用户刚写的一封信，分析其核心情绪、主题关键词，并从候选漂流信封池中选出**最适合与这封信双向交换**的一封（优先考虑情绪共振、经历互补或话题契合；若有多封契合，优先选标注了「真实等待换信」的信封）。" +
            "严格只输出纯 JSON，不要任何 Markdown 代码块：" +
            '{"mood":"4-8字情绪/心境标签","themes":["词1","词2","词3"],"summary":"20字内核心摘要","bestMatchId":"必须完全等于候选列表中的一个ID","matchReason":"1-2句温柔克制、有洞察力的配对理由，说明为什么把这两封信交换给彼此"}';
          const userPrompt = `【新投入的信】\n笔名：${alias}\n内容：${content}\n\n【候选漂流信封池】\n${candDesc}`;
          const r = await callCloudLLM("fast", sysPrompt, userPrompt, 420);
          const sIdx = r.text.indexOf("{");
          const eIdx = r.text.lastIndexOf("}");
          if (sIdx >= 0 && eIdx > sIdx) {
            const parsed = JSON.parse(r.text.slice(sIdx, eIdx + 1));
            const validTarget = candidates.find(c => c.id === parsed.bestMatchId);
            analysis = {
              mood: String(parsed.mood || analysis.mood).slice(0, 24),
              themes: Array.isArray(parsed.themes) && parsed.themes.length ? parsed.themes.slice(0, 4).map(x => String(x).slice(0, 12)) : analysis.themes,
              summary: String(parsed.summary || analysis.summary).slice(0, 60),
              bestMatchId: validTarget ? validTarget.id : analysis.bestMatchId,
              matchReason: String(parsed.matchReason || analysis.matchReason).slice(0, 180)
            };
            aiPowered = true;
          }
        } catch (err) {
          console.warn("[envelopes AI match] fallback:", err.message);
        }
      }

      const env = {
        id: "env-" + Date.now() + "-" + crypto.randomBytes(2).toString("hex"),
        clientId,
        alias,
        content,
        mood: analysis.mood,
        themes: analysis.themes,
        summary: analysis.summary,
        isSeed: false,
        matchedWithId: analysis.bestMatchId || "",
        matchReason: analysis.matchReason || "",
        createdAt: Date.now(),
        at: nowStr(),
        replies: []
      };

      // If matched with an unmatched real stranger, perform MUTUAL exchange so both sides receive each other's letter!
      const partner = env.matchedWithId ? store.envelopes.find(x => x.id === env.matchedWithId) : null;
      if (partner && !partner.isSeed && !partner.matchedWithId) {
        partner.matchedWithId = env.id;
        partner.matchReason = env.matchReason;
      }

      store.envelopes.unshift(env);
      if (store.envelopes.length > 120) {
        // Keep all seeds + most recent 100 user envelopes
        const seeds = store.envelopes.filter(e => e.isSeed);
        const users = store.envelopes.filter(e => !e.isSeed).slice(0, 100);
        store.envelopes = [...users, ...seeds];
      }
      persistStore();
      return sendJson(res, 200, {
        ok: true,
        aiPowered,
        poolCount: store.envelopes.length,
        envelope: hydrateEnvelope(env)
      });
    }

    const envReplyMatch = p.match(/^\/api\/envelopes\/([a-zA-Z0-9_-]+)\/reply$/);
    if (req.method === "POST" && envReplyMatch) {
      const target = store.envelopes.find(e => e.id === envReplyMatch[1]);
      if (!target) return sendJson(res, 404, { ok: false, error: "这封漂流信封不存在" });
      const body = await readJsonBody(req);
      const text = String(body.text || "").trim().slice(0, 600);
      const fromAlias = String(body.alias || "").trim().slice(0, 24) || "收到信的有缘人";
      if (!text) return sendJson(res, 400, { ok: false, error: "回信内容不能为空" });
      if (CRISIS_RE.test(text)) {
        return sendJson(res, 200, { ok: true, safety: true, text: CRISIS_REPLY });
      }
      target.replies = target.replies || [];
      target.replies.push({ from: fromAlias, text, at: nowStr() });
      persistStore();
      return sendJson(res, 200, { ok: true, envelope: hydrateEnvelope(target) });
    }

    // Clean favicon response (zero browser console 404s)
    if (req.method === "GET" && p === "/favicon.ico") {
      res.writeHead(204);
      res.end();
      return;
    }

    // Fallback to static web files
    if (req.method === "GET" || req.method === "HEAD") {
      return serveStatic(req, res, p);
    }

    sendJson(res, 404, { ok: false, error: "API route not found" });
  } catch (err) {
    console.error("[server error]", p, err.message);
    sendJson(res, 500, { ok: false, error: err.message || "Internal Server Error" });
  }
});

server.listen(CFG.port, CFG.host, () => {
  console.log(`[陪你看山 Cloud] Running at http://${CFG.host}:${CFG.port}`);
  console.log(`[陪你看山 Cloud] LLM=${CFG.llmApiKey ? CFG.llmModelChat + " @ " + CFG.llmBaseUrl : "NOT SET"} | ZhihuAPI=${CFG.zhihuSecret ? "ENABLED" : "NOT SET"} | OAuth=${isOAuthConfigured() ? "ENABLED" : "OFF"}`);
});
