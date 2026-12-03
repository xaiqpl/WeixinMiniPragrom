import express from "express";
import cors from "cors";
import bcrypt from "bcryptjs";
import jwt from "jsonwebtoken";
import * as db from "./db.js";

const PORT = Number(process.env.PORT || 8000);
const JWT_SECRET = process.env.JWT_SECRET || ("dev-" + Math.random().toString(36).slice(2) + Date.now());
const TOKEN_TTL = "30d";

const allowedOrigins = (process.env.ALLOWED_ORIGINS || "")
  .split(",")
  .map((s) => s.trim())
  .filter(Boolean);

const app = express();
app.set("trust proxy", 1);
app.use(cors({
  origin: allowedOrigins.length ? allowedOrigins : true,
  credentials: true,
  methods: ["GET", "POST", "PUT", "OPTIONS"],
  allowedHeaders: ["Content-Type", "Authorization"],
}));
app.use(express.json({ limit: "256kb" }));

/* ---------- 工具 ---------- */
function ok(res, data) { res.json({ ok: true, ...data }); }
function fail(res, status, message) { res.status(status).json({ ok: false, error: message }); }

function isEmail(s) { return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(String(s || "").trim()); }

function signToken(user) {
  return jwt.sign({ id: user.id, email: user.email }, JWT_SECRET, { expiresIn: TOKEN_TTL });
}

function verifyToken(req) {
  const h = req.headers.authorization || "";
  const m = /^Bearer\s+(.+)$/.exec(h);
  if (!m) return null;
  try { return jwt.verify(m[1].trim(), JWT_SECRET); }
  catch { return null; }
}

function requireAuth(req, res, next) {
  const payload = verifyToken(req);
  if (!payload) return fail(res, 401, "未登录或登录已过期");
  req.userId = payload.id;
  next();
}

function dbGuard(req, res, next) {
  if (!db.isReady()) return fail(res, 503, "数据库尚未配置，暂不支持云端同步");
  next();
}

function validateGrade(g) {
  const n = Number(g);
  return Number.isInteger(n) && n >= 1 && n <= 9;
}

/* ---------- 健康检查 ---------- */
app.get("/api/health", (req, res) => {
  ok(res, { mode: db.getMode(), ready: db.isReady(), time: new Date().toISOString() });
});

/* ---------- 注册 ---------- */
app.post("/api/auth/register", dbGuard, async (req, res) => {
  try {
    const { name, email, password, grade } = req.body || {};
    if (!name || !String(name).trim()) return fail(res, 400, "请填写姓名");
    if (!isEmail(email)) return fail(res, 400, "邮箱格式不正确");
    if (!password || String(password).length < 6) return fail(res, 400, "密码至少 6 位");
    if (!validateGrade(grade)) return fail(res, 400, "请选择 1-9 年级");

    const exists = await db.findUserByEmail(email);
    if (exists) return fail(res, 409, "该邮箱已注册，请直接登录");

    const hash = await bcrypt.hash(String(password), 10);
    const user = await db.createUser({ name: String(name).trim(), email, passwordHash: hash, grade });
    const token = signToken(user);
    ok(res, { user, token });
  } catch (e) {
    console.error("[register]", e);
    fail(res, 500, "注册失败，请稍后重试");
  }
});

/* ---------- 登录 ---------- */
app.post("/api/auth/login", dbGuard, async (req, res) => {
  try {
    const { email, password } = req.body || {};
    if (!isEmail(email) || !password) return fail(res, 400, "请输入邮箱和密码");
    const user = await db.findUserByEmail(email);
    if (!user) return fail(res, 401, "该邮箱尚未注册");
    const hash = await db.getPasswordHashById(user.id);
    const valid = hash ? await bcrypt.compare(String(password), hash) : false;
    if (!valid) return fail(res, 401, "密码不正确");
    const token = signToken(user);
    ok(res, { user, token });
  } catch (e) {
    console.error("[login]", e);
    fail(res, 500, "登录失败，请稍后重试");
  }
});

/* ---------- 当前用户 ---------- */
app.get("/api/auth/me", requireAuth, dbGuard, async (req, res) => {
  try {
    const user = await db.findUserById(req.userId);
    if (!user) return fail(res, 404, "用户不存在");
    ok(res, { user });
  } catch (e) {
    console.error("[me]", e);
    fail(res, 500, "获取用户信息失败");
  }
});

/* ---------- 读取进度 ---------- */
app.get("/api/progress", requireAuth, dbGuard, async (req, res) => {
  try {
    const data = await db.getProgress(req.userId) || null;
    ok(res, { data });
  } catch (e) {
    console.error("[get progress]", e);
    fail(res, 500, "读取进度失败");
  }
});

/* ---------- 写入进度 ---------- */
app.put("/api/progress", requireAuth, dbGuard, async (req, res) => {
  try {
    const data = req.body && req.body.data;
    if (!data || typeof data !== "object") return fail(res, 400, "进度数据格式不正确");
    // 只保留白名单字段，防止异常数据写库
    const clean = {
      xp: Number(data.xp) || 0,
      streak: Number(data.streak) || 0,
      lastStudyDate: String(data.lastStudyDate || ""),
      activity: data.activity && typeof data.activity === "object" ? data.activity : {},
      units: data.units && typeof data.units === "object" ? data.units : {},
      achievements: Array.isArray(data.achievements) ? data.achievements : [],
      perfects: Number(data.perfects) || 0,
      createdAt: String(data.createdAt || ""),
    };
    await db.upsertProgress(req.userId, clean);
    ok(res, {});
  } catch (e) {
    console.error("[put progress]", e);
    fail(res, 500, "保存进度失败");
  }
});

/* ---------- 根路由（探活） ---------- */
app.get("/", (req, res) => {
  res.type("text/plain").send("qiming-backend ok");
});

/* ---------- 启动 ---------- */
async function bootstrap() {
  await db.init();
  app.listen(PORT, "0.0.0.0", () => {
    console.log(`[server] listening on 0.0.0.0:${PORT} (db mode=${db.getMode()})`);
  });
}

bootstrap().catch((e) => {
  console.error("[bootstrap] fatal:", e);
  process.exit(1);
});
