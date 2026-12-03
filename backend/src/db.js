import mysql from "mysql2/promise";

/* 启明学堂数据访问层
 *
 * 三种模式（按启动时环境变量决定）：
 *   - mysql  : DB_HOST 存在时使用，生产模式，数据持久化。启动自动建表。
 *   - memory : DB_MODE=memory 时使用，仅用于本地联调，进程重启即丢失。
 *   - none   : 两者都没有，数据库不可用，接口返回 503，前端回退本地存储。
 */

const SCHEMA = [
  `CREATE TABLE IF NOT EXISTS users (
    id VARCHAR(32) PRIMARY KEY,
    name VARCHAR(64) NOT NULL,
    email VARCHAR(128) NOT NULL UNIQUE,
    password_hash VARCHAR(128) NOT NULL,
    grade INT NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;`,
  `CREATE TABLE IF NOT EXISTS progress (
    user_id VARCHAR(32) PRIMARY KEY,
    data JSON NOT NULL,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;`,
];

const state = {
  mode: "none",
  pool: null,
  memUsers: new Map(),   // id -> user
  memProgress: new Map(), // id -> data
};

function uid() {
  return "u" + Date.now().toString(36) + Math.random().toString(36).slice(2, 8);
}

export async function init() {
  if (process.env.DB_HOST) {
    state.pool = mysql.createPool({
      host: process.env.DB_HOST,
      port: Number(process.env.DB_PORT || 3306),
      user: process.env.DB_USER,
      password: process.env.DB_PASSWORD,
      database: process.env.DB_NAME,
      waitForConnections: true,
      connectionLimit: 8,
      charset: "utf8mb4",
    });
    for (const sql of SCHEMA) await state.pool.query(sql);
    state.mode = "mysql";
    console.log("[db] connected to mysql:", process.env.DB_HOST, "/", process.env.DB_NAME);
    return;
  }
  if (process.env.DB_MODE === "memory") {
    state.mode = "memory";
    console.warn("[db] running in MEMORY mode (not durable — for local dev only)");
    return;
  }
  state.mode = "none";
  console.warn("[db] no DB configured — progress API will return 503");
}

export function getMode() { return state.mode; }
export function isReady() { return state.mode !== "none"; }

function toUser(row) {
  if (!row) return null;
  return {
    id: row.id,
    name: row.name,
    email: row.email,
    grade: Number(row.grade),
    createdAt: row.created_at ? new Date(row.created_at).toISOString().slice(0, 10) : "",
  };
}

export async function findUserByEmail(email) {
  const key = String(email || "").toLowerCase().trim();
  if (state.mode === "mysql") {
    const [rows] = await state.pool.query("SELECT * FROM users WHERE LOWER(email) = ? LIMIT 1", [key]);
    return toUser(rows[0] || null);
  }
  if (state.mode === "memory") {
    for (const u of state.memUsers.values()) if (u.email.toLowerCase() === key) return toUser(u);
  }
  return null;
}

export async function findUserById(id) {
  if (state.mode === "mysql") {
    const [rows] = await state.pool.query("SELECT * FROM users WHERE id = ? LIMIT 1", [id]);
    return toUser(rows[0] || null);
  }
  if (state.mode === "memory") return toUser(state.memUsers.get(id) || null);
  return null;
}

export async function createUser({ name, email, passwordHash, grade }) {
  const id = uid();
  if (state.mode === "mysql") {
    await state.pool.query(
      "INSERT INTO users (id, name, email, password_hash, grade) VALUES (?, ?, ?, ?, ?)",
      [id, name, email.toLowerCase().trim(), passwordHash, Number(grade)]
    );
  } else if (state.mode === "memory") {
    const u = { id, name, email: email.toLowerCase().trim(), password_hash: passwordHash, grade: Number(grade), created_at: new Date() };
    state.memUsers.set(id, u);
  }
  return findUserById(id);
}

// 登录校验密码时需要拿到 password_hash
export async function getPasswordHashById(id) {
  if (state.mode === "mysql") {
    const [rows] = await state.pool.query("SELECT password_hash FROM users WHERE id = ? LIMIT 1", [id]);
    return rows[0] ? rows[0].password_hash : null;
  }
  if (state.mode === "memory") {
    const u = state.memUsers.get(id);
    return u ? u.password_hash : null;
  }
  return null;
}

export async function getProgress(userId) {
  if (state.mode === "mysql") {
    const [rows] = await state.pool.query("SELECT data FROM progress WHERE user_id = ? LIMIT 1", [userId]);
    return rows[0] ? (typeof rows[0].data === "string" ? JSON.parse(rows[0].data) : rows[0].data) : null;
  }
  if (state.mode === "memory") return state.memProgress.get(userId) || null;
  return null;
}

export async function upsertProgress(userId, data) {
  const json = JSON.stringify(data);
  if (state.mode === "mysql") {
    await state.pool.query(
      "INSERT INTO progress (user_id, data) VALUES (?, ?) ON DUPLICATE KEY UPDATE data = VALUES(data)",
      [userId, json]
    );
  } else if (state.mode === "memory") {
    state.memProgress.set(userId, data);
  }
}
