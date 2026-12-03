/* =========================================================
   启明学堂 · 应用逻辑
   ========================================================= */
(function () {
  "use strict";

  /* ---------------- 基础配置 ---------------- */
  var SUBJECTS = {
    chinese:   { name: "语文", en: "Chinese",   emoji: "📖", desc: "字词句篇，读写的世界", grad: "linear-gradient(135deg,#ff9a6b,#ff5d7f)" },
    math:      { name: "数学", en: "Math",      emoji: "📐", desc: "数与形，逻辑的体操", grad: "linear-gradient(135deg,#5f8dff,#22d3ee)" },
    english:   { name: "英语", en: "English",   emoji: "🌍", desc: "听说读写，走向世界", grad: "linear-gradient(135deg,#9b7bff,#ff7ac6)" },
    physics:   { name: "物理", en: "Physics",   emoji: "⚡", desc: "力热光电，探索自然", grad: "linear-gradient(135deg,#22d3ee,#4f7cff)" },
    chemistry: { name: "化学", en: "Chemistry", emoji: "🧪", desc: "微观世界，变化之美", grad: "linear-gradient(135deg,#34d399,#22d3ee)" },
    biology:   { name: "生物", en: "Biology",   emoji: "🌿", desc: "生命现象，万物之理", grad: "linear-gradient(135deg,#a3e635,#34d399)" }
  };
  var SUBJECT_ORDER = ["chinese", "math", "english", "physics", "chemistry", "biology"];
  var GRADE_NAMES = { 1: "一年级", 2: "二年级", 3: "三年级", 4: "四年级", 5: "五年级", 6: "六年级", 7: "七年级", 8: "八年级", 9: "九年级" };
  var LETTERS = ["A", "B", "C", "D"];

  var ACHIEVEMENTS = [
    { id: "first_lesson", name: "启程之光", desc: "完成第一个单元的练习", emoji: "🌱" },
    { id: "first_perfect", name: "满分初体验", desc: "练习获得满分", emoji: "💯" },
    { id: "perfect_3", name: "精益求精", desc: "累计 3 次满分通关", emoji: "✨" },
    { id: "units_5", name: "渐入佳境", desc: "累计完成 5 个单元", emoji: "🚀" },
    { id: "units_15", name: "学有所成", desc: "累计完成 15 个单元", emoji: "🏆" },
    { id: "streak_3", name: "坚持之星", desc: "连续学习 3 天", emoji: "🔥" },
    { id: "streak_7", name: "七日之约", desc: "连续学习 7 天", emoji: "📅" },
    { id: "xp_300", name: "能量满满", desc: "累计获得 300 XP", emoji: "⚡" },
    { id: "xp_1000", name: "学霸之路", desc: "累计获得 1000 XP", emoji: "👑" },
    { id: "all_subjects", name: "全面开花", desc: "六个学科都完成过练习", emoji: "🌈" },
    { id: "grade_complete", name: "年级通关", desc: "完成当前年级全部单元", emoji: "🎓" }
  ];

  var STORE_USERS = "qiming.users";
  var STORE_SESSION = "qiming.session";
  var STORE_DATA = "qiming.data.";

  /* ---------------- 存储 ---------------- */
  function read(key, fallback) {
    try {
      var raw = localStorage.getItem(key);
      return raw ? JSON.parse(raw) : fallback;
    } catch (e) { return fallback; }
  }
  function write(key, value) {
    try { localStorage.setItem(key, JSON.stringify(value)); } catch (e) {}
  }
  function getUsers() { return read(STORE_USERS, []); }
  function saveUsers(list) { write(STORE_USERS, list); }
  function hashPassword(pw) {
    try { return btoa(unescape(encodeURIComponent("qiming::" + pw))).slice(0, 28); }
    catch (e) { return "h" + pw.length; }
  }
  function newId() { return "u" + Date.now().toString(36) + Math.random().toString(36).slice(2, 6); }

  /* ---------------- 时间 ---------------- */
  function dateKey(d) {
    var y = d.getFullYear();
    var m = String(d.getMonth() + 1).padStart(2, "0");
    var day = String(d.getDate()).padStart(2, "0");
    return y + "-" + m + "-" + day;
  }
  function todayKey() { return dateKey(new Date()); }
  function daysAgo(n) { var d = new Date(); d.setDate(d.getDate() - n); return d; }
  function fmtDate(str) {
    if (!str) return "";
    var p = str.split("-");
    return p[1] + "月" + p[2] + "日";
  }

  /* ---------------- 状态 ---------------- */
  var currentUser = null;
  var userData = null;
  var lessonState = { unitId: null, step: 0 };
  var quiz = null;
  var lastResult = null;
  var exportConfig = null;
  var exportPaper = null;

  /* ---------------- 数据工具 ---------------- */
  function defaultData() {
    return {
      xp: 0,
      streak: 0,
      lastStudyDate: "",
      activity: {},
      units: {},
      achievements: [],
      perfects: 0,
      createdAt: todayKey()
    };
  }
  function loadData(userId) {
    var data = read(STORE_DATA + userId, null);
    if (!data) { data = defaultData(); write(STORE_DATA + userId, data); }
    data.activity = data.activity || {};
    data.units = data.units || {};
    data.achievements = data.achievements || [];
    data.perfects = data.perfects || 0;
    return data;
  }
  function saveData() {
    if (currentUser) write(STORE_DATA + currentUser.id, userData);
    scheduleCloudPush();
  }

  /* ---------------- 云同步（后端 API） ----------------
   * 有后端且健康时走云端注册/登录与进度同步；
   * 任何网络异常都自动回退到 localStorage，保证站点永不可用。 */
  var STORE_TOKEN = "qiming.token";
  var API_BASE = (window.__API_BASE__ || "").replace(/\/+$/, "");
  var cloudReady = false;
  var cloudToken = read(STORE_TOKEN, "");

  function apiFetch(path, opts) {
    opts = opts || {};
    var headers = opts.headers || {};
    headers["Content-Type"] = "application/json";
    if (cloudToken) headers["Authorization"] = "Bearer " + cloudToken;
    return fetch(API_BASE + path, Object.assign({}, opts, { headers: headers }))
      .then(function (r) { return r.json().catch(function () { return null; }); })
      .catch(function () { return null; }); // 网络失败 → null
  }
  function cloudCheck() {
    if (!API_BASE) { cloudReady = false; return Promise.resolve(false); }
    return apiFetch("/api/health").then(function (r) {
      cloudReady = !!(r && r.ok && r.ready);
      return cloudReady;
    });
  }
  function cloudRegister(name, email, password, grade) {
    return apiFetch("/api/auth/register", {
      method: "POST",
      body: JSON.stringify({ name: name, email: email, password: password, grade: grade })
    });
  }
  function cloudLogin(email, password) {
    return apiFetch("/api/auth/login", {
      method: "POST",
      body: JSON.stringify({ email: email, password: password })
    });
  }
  function cloudGetProgress() {
    return apiFetch("/api/progress").then(function (r) { return (r && r.ok) ? r.data : null; });
  }
  function cloudPutProgress(data) {
    return apiFetch("/api/progress", { method: "PUT", body: JSON.stringify({ data: data }) })
      .then(function (r) { return !!(r && r.ok); });
  }
  var pushTimer = null;
  function scheduleCloudPush() {
    if (!cloudReady || !cloudToken || !currentUser) return;
    clearTimeout(pushTimer);
    pushTimer = setTimeout(function () { cloudPutProgress(userData); }, 800);
  }
  function hydrateCloudProgress() {
    if (!cloudReady || !cloudToken || !currentUser) return;
    cloudGetProgress().then(function (data) {
      if (!data || !currentUser) return;
      userData = data;
      userData.activity = userData.activity || {};
      userData.units = userData.units || {};
      userData.achievements = userData.achievements || [];
      userData.perfects = userData.perfects || 0;
      write(STORE_DATA + currentUser.id, userData);
      updateChrome();
      route();
    });
  }

  function courseOf(grade, subject) {
    var g = window.CURRICULUM[grade];
    return g && g[subject] ? g[subject] : null;
  }
  function gradeSubjects(grade) {
    var g = window.CURRICULUM[grade] || {};
    return SUBJECT_ORDER.filter(function (s) { return !!g[s]; });
  }
  function unitId(grade, subject, index) { return grade + "-" + subject + "-" + index; }
  function parseUnitId(id) {
    var parts = String(id).split("-");
    return { grade: Number(parts[0]), subject: parts[1], index: Number(parts[2]) };
  }
  function getUnit(id) {
    var p = parseUnitId(id);
    var course = courseOf(p.grade, p.subject);
    if (!course || !course.units[p.index]) return null;
    return { id: id, grade: p.grade, subject: p.subject, index: p.index, unit: course.units[p.index] };
  }
  function unitsOf(grade, subject) {
    var course = courseOf(grade, subject);
    if (!course) return [];
    return course.units.map(function (u, i) {
      return { id: unitId(grade, subject, i), index: i, unit: u };
    });
  }
  function rec(id) {
    return userData.units[id] || { best: 0, stars: 0, attempts: 0, completed: false, lastAt: "" };
  }
  function isDone(id) { return !!rec(id).completed; }

  function subjectStat(grade, subject) {
    var list = unitsOf(grade, subject);
    var done = 0, scoreSum = 0, scored = 0;
    list.forEach(function (u) {
      var r = rec(u.id);
      if (r.completed) done++;
      if (r.completed && r.attempts > 0) { scoreSum += r.best; scored++; }
    });
    return {
      total: list.length,
      done: done,
      pct: list.length ? Math.round(done / list.length * 100) : 0,
      avg: scored ? Math.round(scoreSum / scored) : null,
      units: list
    };
  }
  function gradeStat(grade) {
    var subjects = gradeSubjects(grade);
    var total = 0, done = 0;
    subjects.forEach(function (s) {
      var st = subjectStat(grade, s);
      total += st.total; done += st.done;
    });
    return { total: total, done: done, pct: total ? Math.round(done / total * 100) : 0 };
  }
  function totalCompleted() {
    var n = 0;
    Object.keys(userData.units).forEach(function (k) {
      if (userData.units[k] && userData.units[k].completed) n++;
    });
    return n;
  }
  function levelInfo(xp) {
    var per = 150;
    var level = Math.floor(xp / per) + 1;
    return { level: level, pct: Math.round((xp % per) / per * 100) };
  }

  /* ---------------- 推荐 ---------------- */
  function recommend(grade) {
    var subjects = gradeSubjects(grade);
    var firstIncomplete = null;
    var weakest = null;

    subjects.forEach(function (s) {
      var st = subjectStat(grade, s);
      var incomplete = st.units.filter(function (u) { return !isDone(u.id); });
      if (incomplete.length && !firstIncomplete) {
        firstIncomplete = { subject: s, unit: incomplete[0] };
      }
      if (st.done > 0 && st.avg !== null) {
        if (!weakest || st.avg < weakest.avg) weakest = { subject: s, avg: st.avg, incomplete: incomplete };
      }
    });

    if (weakest && weakest.incomplete.length) {
      return {
        unitId: weakest.incomplete[0].id,
        subject: weakest.subject,
        unit: weakest.incomplete[0].unit,
        reason: SUBJECTS[weakest.subject].name + "正确率 " + weakest.avg + "%，先巩固这里最高效"
      };
    }
    if (firstIncomplete) {
      return {
        unitId: firstIncomplete.unit.id,
        subject: firstIncomplete.subject,
        unit: firstIncomplete.unit.unit,
        reason: "从" + SUBJECTS[firstIncomplete.subject].name + "的第一节开始，找回学习节奏"
      };
    }
    if (weakest) {
      var st2 = subjectStat(grade, weakest.subject);
      var last = st2.units[st2.units.length - 1];
      return {
        unitId: last.id,
        subject: weakest.subject,
        unit: last.unit,
        reason: "本年级课程已全部完成，复习" + SUBJECTS[weakest.subject].name + "保持手感"
      };
    }
    return null;
  }

  /* ---------------- 成就 ---------------- */
  function achievementDef(id) {
    for (var i = 0; i < ACHIEVEMENTS.length; i++) if (ACHIEVEMENTS[i].id === id) return ACHIEVEMENTS[i];
    return null;
  }
  function unlockedIds() {
    return userData.achievements.map(function (a) { return a.id; });
  }
  function checkAchievements() {
    var unlocked = unlockedIds();
    var newly = [];
    var completed = totalCompleted();
    var gs = gradeStat(currentUser.grade);
    var touched = {};
    Object.keys(userData.units).forEach(function (k) {
      if (userData.units[k] && userData.units[k].completed) {
        var p = parseUnitId(k);
        touched[p.subject] = true;
      }
    });
    var conditions = {
      first_lesson: completed >= 1,
      first_perfect: userData.perfects >= 1,
      perfect_3: userData.perfects >= 3,
      units_5: completed >= 5,
      units_15: completed >= 15,
      streak_3: userData.streak >= 3,
      streak_7: userData.streak >= 7,
      xp_300: userData.xp >= 300,
      xp_1000: userData.xp >= 1000,
      all_subjects: Object.keys(touched).length >= 6,
      grade_complete: gs.total > 0 && gs.done >= gs.total
    };
    ACHIEVEMENTS.forEach(function (def) {
      if (unlocked.indexOf(def.id) === -1 && conditions[def.id]) {
        userData.achievements.push({ id: def.id, date: todayKey() });
        newly.push(def);
      }
    });
    return newly;
  }

  /* ---------------- 学习行为 ---------------- */
  function markStudy() {
    var today = todayKey();
    if (userData.lastStudyDate === today) return;
    if (userData.lastStudyDate === dateKey(daysAgo(1))) userData.streak += 1;
    else userData.streak = 1;
    userData.lastStudyDate = today;
  }
  function addActivity(count) {
    var key = todayKey();
    userData.activity[key] = (userData.activity[key] || 0) + count;
  }

  /* ---------------- 渲染工具 ---------------- */
  function esc(s) {
    return String(s).replace(/[&<>"']/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
    });
  }

  /* ---------------- 填空题支持 ---------------- */
  var FILL_MARK = "___";
  function isFill(q) { return q && q.type === "fill"; }
  function fillAnswerList(q) {
    if (q && Array.isArray(q.answer)) return q.answer;
    return q && q.answer != null ? [q.answer] : [];
  }
  function fillNorm(v) { return String(v == null ? "" : v).trim(); }
  function fillCorrect(q, input) {
    var inp = fillNorm(input);
    if (inp === "") return false;
    return fillAnswerList(q).some(function (a) {
      var aa = fillNorm(a);
      if (inp === aa) return true;
      var n1 = Number(inp), n2 = Number(aa);
      if (!isNaN(n1) && !isNaN(n2) && aa !== "") return n1 === n2;
      return inp.toLowerCase() === aa.toLowerCase();
    });
  }
  function fillDisplayAnswer(q) {
    return fillAnswerList(q).map(function (a) { return String(a); }).join(" / ");
  }
  function fillTextParts(q) { return String(q.text).split(FILL_MARK); }
  /* 练习页：空位渲染为输入框或答题结果 */
  function fillQuizHTML(q) {
    var parts = fillTextParts(q).map(esc);
    var widget;
    if (quiz && quiz.answered) {
      var ok = fillCorrect(q, quiz.fillValue);
      widget = '<span class="fill-blank ' + (ok ? "ok" : "no") + '">' + esc(quiz.fillValue) + "</span>";
    } else {
      widget = '<input class="fill-input" type="text" inputmode="numeric" data-fill-input autocomplete="off" />';
    }
    return parts.join(widget);
  }
  /* 试卷页：空位渲染为下划线，便于打印书写 */
  function fillPaperHTML(q) {
    return fillTextParts(q).map(esc).join('<span class="q-blank"></span>');
  }

  function initial(name) { return (String(name || "学").trim().charAt(0) || "学").toUpperCase(); }
  function greeting() {
    var h = new Date().getHours();
    if (h < 6) return "夜深了";
    if (h < 11) return "早上好";
    if (h < 14) return "中午好";
    if (h < 18) return "下午好";
    return "晚上好";
  }
  function ringSVG(pct, size, stroke, id) {
    var r = (size - stroke) / 2;
    var c = 2 * Math.PI * r;
    var off = c * (1 - Math.max(0, Math.min(100, pct)) / 100);
    return '<svg width="' + size + '" height="' + size + '" viewBox="0 0 ' + size + ' ' + size + '">' +
      '<defs><linearGradient id="' + id + '" x1="0" y1="0" x2="1" y2="1">' +
      '<stop offset="0" stop-color="#8b7bff"/><stop offset="1" stop-color="#22d3ee"/></linearGradient></defs>' +
      '<circle class="ring-track" cx="' + size / 2 + '" cy="' + size / 2 + '" r="' + r + '" stroke-width="' + stroke + '"/>' +
      '<circle class="ring-value" cx="' + size / 2 + '" cy="' + size / 2 + '" r="' + r + '" stroke="url(#' + id + ')" stroke-width="' + stroke + '" stroke-dasharray="' + c.toFixed(1) + '" stroke-dashoffset="' + off.toFixed(1) + '"/>' +
      '</svg>';
  }
  function starsHTML(n, size) {
    var s = "";
    for (var i = 0; i < 3; i++) {
      s += '<span class="' + (i < n ? "on" : "off") + '">★</span>';
    }
    return '<span class="stars" style="font-size:' + (size || 13) + 'px">' + s + "</span>";
  }

  /* ---------------- 登录注册 ---------------- */
  function showAuth() {
    document.getElementById("authScreen").classList.remove("hidden");
    document.getElementById("appScreen").classList.add("hidden");
  }
  function showApp() {
    document.getElementById("authScreen").classList.add("hidden");
    document.getElementById("appScreen").classList.remove("hidden");
  }
  function setSession(user) {
    currentUser = user;
    userData = loadData(user.id);
    exportConfig = null;
    exportPaper = null;
    localStorage.setItem(STORE_SESSION, user.id);
    showApp();
    updateChrome();
    if (!location.hash || location.hash === "#/" || location.hash === "#") location.hash = "#/home";
    route();
    hydrateCloudProgress();
  }
  function setCloudSession(user, token) {
    cloudToken = token || "";
    if (cloudToken) write(STORE_TOKEN, cloudToken); else localStorage.removeItem(STORE_TOKEN);
    setSession(user);
  }
  function logout() {
    localStorage.removeItem(STORE_SESSION);
    localStorage.removeItem(STORE_TOKEN);
    cloudToken = "";
    currentUser = null; userData = null; quiz = null; lastResult = null;
    showAuth();
  }

  /* 登录/注册：优先走云端；云端不可用或网络失败时自动回退本地 */
  function tryLogin(email, password) {
    if (cloudReady) {
      return cloudLogin(email, password).then(function (r) {
        if (r && r.ok) { setCloudSession(r.user, r.token); return ""; }
        if (r === null) return login(email, password); // 网络失败 → 本地
        return r.error || "登录失败，请稍后重试";
      });
    }
    return Promise.resolve(login(email, password));
  }
  function tryRegister(name, email, password, grade) {
    if (cloudReady) {
      return cloudRegister(name, email, password, grade).then(function (r) {
        if (r && r.ok) { setCloudSession(r.user, r.token); return ""; }
        if (r === null) return register(name, email, password, grade);
        return r.error || "注册失败，请稍后重试";
      });
    }
    return Promise.resolve(register(name, email, password, grade));
  }

  function login(email, password) {
    var users = getUsers();
    var target = users.filter(function (u) { return u.email.toLowerCase() === email.toLowerCase().trim(); })[0];
    if (!target) return "该邮箱尚未注册，请先注册";
    if (target.pass !== hashPassword(password)) return "密码不正确，请重试";
    setSession(target);
    return "";
  }
  function register(name, email, password, grade) {
    var users = getUsers();
    var exists = users.some(function (u) { return u.email.toLowerCase() === email.toLowerCase().trim(); });
    if (exists) return "该邮箱已注册，请直接登录";
    var user = {
      id: newId(),
      name: name.trim(),
      email: email.trim(),
      pass: hashPassword(password),
      grade: Number(grade),
      createdAt: todayKey()
    };
    users.push(user);
    saveUsers(users);
    write(STORE_DATA + user.id, defaultData());
    setSession(user);
    return "";
  }
  function seedDemo() {
    var users = getUsers();
    var demo = users.filter(function (u) { return u.email === "demo@qiming.cn"; })[0];
    if (!demo) {
      demo = { id: "demo", name: "林小满", email: "demo@qiming.cn", pass: hashPassword("123456"), grade: 8, createdAt: todayKey() };
      users.push(demo);
      saveUsers(users);
    }
    var data = read(STORE_DATA + demo.id, null);
    if (!data) {
      data = defaultData();
      data.xp = 360;
      data.streak = 4;
      data.perfects = 2;
      data.lastStudyDate = dateKey(daysAgo(1));
      data.createdAt = dateKey(daysAgo(24));
      data.units = {
        "8-chinese-0": { completed: true, best: 67, stars: 2, attempts: 1, lastAt: dateKey(daysAgo(5)) },
        "8-math-0": { completed: true, best: 100, stars: 3, attempts: 2, lastAt: dateKey(daysAgo(3)) },
        "8-math-1": { completed: true, best: 67, stars: 2, attempts: 1, lastAt: dateKey(daysAgo(2)) },
        "8-english-0": { completed: true, best: 33, stars: 0, attempts: 1, lastAt: dateKey(daysAgo(1)) },
        "8-physics-0": { completed: true, best: 100, stars: 3, attempts: 1, lastAt: dateKey(daysAgo(4)) }
      };
      data.achievements = [
        { id: "first_lesson", date: dateKey(daysAgo(6)) },
        { id: "first_perfect", date: dateKey(daysAgo(5)) },
        { id: "units_5", date: dateKey(daysAgo(2)) },
        { id: "streak_3", date: dateKey(daysAgo(2)) },
        { id: "xp_300", date: dateKey(daysAgo(1)) }
      ];
      data.activity = {};
      [[6, 9], [5, 12], [4, 6], [3, 15], [2, 9], [1, 12]].forEach(function (pair) {
        data.activity[dateKey(daysAgo(pair[0]))] = pair[1];
      });
      write(STORE_DATA + demo.id, data);
    }
    setSession(demo);
  }

  /* ---------------- 顶栏 ---------------- */
  function updateChrome(page) {
    if (!currentUser) return;
    var lv = levelInfo(userData.xp);
    document.getElementById("gradeLabel").textContent = GRADE_NAMES[currentUser.grade] || "一年级";
    document.getElementById("levelNum").textContent = "Lv." + lv.level;
    document.getElementById("levelBarFill").style.width = lv.pct + "%";
    document.getElementById("avatarBtn").textContent = initial(currentUser.name);

    var pageName = page || currentPage();
    document.querySelectorAll("[data-nav]").forEach(function (a) {
      a.classList.toggle("active", a.getAttribute("data-nav") === pageName);
    });
  }
  function currentPage() {
    var raw = (location.hash || "#/home").replace(/^#\/?/, "");
    return raw.split("/")[0] || "home";
  }

  /* ---------------- 首页 ---------------- */
  function renderHome() {
    var grade = currentUser.grade;
    var gs = gradeStat(grade);
    var recUnit = recommend(grade);
    var subjects = gradeSubjects(grade);
    var lv = levelInfo(userData.xp);
    var unlocked = userData.achievements.slice().sort(function (a, b) { return a.date < b.date ? 1 : -1; }).slice(0, 3);

    var html = "";

    html += '<section class="hero">' +
      '<div class="hero-main">' +
      '<div class="hero-eyebrow"><span class="pulse"></span>' + esc(greeting()) + "，" + esc(currentUser.name) + " · " + GRADE_NAMES[grade] + '学习空间</div>' +
      '<h1>今天，也在向 <em>' + esc(recUnit ? SUBJECTS[recUnit.subject].name : "新知识") + "</em> 更进一步</h1>" +
      '<p>已完成 <b style="color:#fff">' + gs.done + "</b> / " + gs.total + " 个单元，累计 " + userData.xp + " XP，连续学习 " + userData.streak + " 天。</p>" +
      (recUnit ? '<div class="hero-reason">🧭 智能推荐：<b>' + esc(recUnit.reason) + "</b></div>" : "") +
      '<div class="hero-actions">' +
      (recUnit ? '<a class="btn btn-primary" href="#/lesson/' + recUnit.unitId + '">继续学习</a>' : '<a class="btn btn-primary" href="#/progress">查看学习报告</a>') +
      '<a class="btn btn-soft" href="#/export">导出练习卷</a>' +
      '<button class="btn btn-ghost" data-action="open-grade">切换年级</button>' +
      "</div></div>" +
      '<div class="hero-ring"><div class="ring-wrap">' + ringSVG(gs.pct, 158, 11, "ringHome") +
      '<div class="ring-center"><b>' + gs.pct + '%</b><span>课程完成度</span></div></div>' +
      "<small>Lv." + lv.level + " · 再获得 " + (150 - userData.xp % 150) + " XP 升级</small>" +
      "</div></section>";

    html += '<div class="stats-strip">' +
      statCard("✅", "v", gs.done, "已完成单元") +
      statCard("⚡", "a", userData.xp, "累计经验 XP") +
      statCard("🔥", "p", userData.streak, "连续学习天数") +
      statCard("🏅", "g", userData.achievements.length, "已解锁成就") +
      "</div>";

    html += '<div class="section-head"><div><h2>我的学科</h2><p>' + GRADE_NAMES[grade] + ' · 共 ' + subjects.length + " 个学科</p></div></div>";
    html += '<div class="subject-grid">';
    subjects.forEach(function (key) {
      var meta = SUBJECTS[key];
      var st = subjectStat(grade, key);
      var next = st.units.filter(function (u) { return !isDone(u.id); })[0];
      var nextLine = next ? "下一节：<b>" + esc(next.unit.title) + "</b>" : "已全部完成，点此复习 🎉";
      var qCount = st.units.reduce(function (sum, u) { return sum + u.unit.questions.length; }, 0);
      html += '<a class="subject-card" href="#/course/' + key + '" style="--sg:' + meta.grad + '">' +
        '<div class="subject-top"><div class="subject-emoji">' + meta.emoji + "</div>" +
        "<div><strong>" + meta.name + "</strong><small>" + st.total + " 个单元 · " + qCount + " 道练习</small></div>" +
        '<span class="subject-arrow">→</span></div>' +
        '<div class="subject-meta"><span>已完成 ' + st.done + " / " + st.total + "</span><span>" + st.pct + "%</span></div>" +
        '<div class="progress-bar"><i style="width:' + st.pct + '%"></i></div>' +
        '<div class="subject-next">' + nextLine + "</div></a>";
    });
    html += "</div>";

    html += '<div class="section-head"><div><h2>最近成就</h2><p>每一次坚持都值得被记录</p></div><a class="link" href="#/progress">查看全部 →</a></div>';
    if (unlocked.length) {
      html += '<div class="ach-row">';
      unlocked.forEach(function (a) {
        var def = achievementDef(a.id);
        if (!def) return;
        html += '<div class="ach-mini"><div class="e">' + def.emoji + "</div><div><strong>" + def.name + "</strong><small>" + fmtDate(a.date) + " 解锁</small></div></div>";
      });
      html += "</div>";
    } else {
      html += '<div class="empty-note">还没有解锁成就，完成第一节练习就能点亮第一枚徽章。</div>';
    }

    document.getElementById("view").innerHTML = html;
    bindView();
  }
  function statCard(emoji, tone, value, label) {
    return '<div class="stat-card"><div class="stat-icon ' + tone + '">' + emoji + "</div><div><b>" + value + "</b><span>" + label + "</span></div></div>";
  }

  /* ---------------- 课程页 ---------------- */
  function renderCourse(subject) {
    if (!courseOf(currentUser.grade, subject)) { location.hash = "#/home"; return; }
    var meta = SUBJECTS[subject];
    var st = subjectStat(currentUser.grade, subject);
    var course = courseOf(currentUser.grade, subject);

    var html = '<div class="crumbs"><a href="#/home">学习首页</a><span>/</span><span>' + GRADE_NAMES[currentUser.grade] + '</span><span>/</span><span style="color:#dbe3f8">' + meta.name + "</span></div>";

    html += '<section class="course-hero" style="--sg:' + meta.grad + '"><div class="course-hero-inner">' +
      '<div class="course-emoji">' + meta.emoji + "</div>" +
      "<div><h1>" + meta.name + "</h1><p>" + GRADE_NAMES[currentUser.grade] + " · " + meta.desc + "</p></div>" +
      '<div class="course-hero-stats">' +
      "<div><b>" + st.total + "</b><span>课程单元</span></div>" +
      "<div><b>" + st.done + "</b><span>已完成</span></div>" +
      "<div><b>" + (st.avg === null ? "—" : st.avg) + "</b><span>平均得分</span></div>" +
      "</div></div></section>";

    html += '<div class="unit-list">';
    st.units.forEach(function (u, i) {
      var r = rec(u.id);
      var doneClass = r.completed ? " done" : "";
      var cta = r.completed ? "复习" : (r.attempts ? "继续" : "开始");
      html += '<div class="unit-item' + doneClass + '" data-unit="' + u.id + '">' +
        '<div class="unit-index">' + String(i + 1).padStart(2, "0") + "</div>" +
        '<div class="unit-body"><strong>' + esc(u.unit.title) + "</strong><small>" + esc(u.unit.intro) + "</small></div>" +
        '<div class="unit-side">' + (r.completed ? starsHTML(r.stars) : "") +
        '<span class="unit-score">' + (r.completed ? r.best + " 分" : u.unit.questions.length + " 题") + "</span>" +
        '<span class="unit-cta">' + cta + " →</span></div></div>";
    });
    html += "</div>";

    document.getElementById("view").innerHTML = html;
    bindView();
  }

  /* ---------------- 学习页 ---------------- */
  function renderLesson(id, keepStep) {
    var u = getUnit(id);
    if (!u) { location.hash = "#/home"; return; }
    if (lessonState.unitId !== id) { lessonState = { unitId: id, step: 0 }; }
    if (!keepStep) lessonState.step = Math.min(lessonState.step, u.unit.concepts.length - 1);

    markStudy();
    saveData();

    var meta = SUBJECTS[u.subject];
    var concepts = u.unit.concepts;
    var step = lessonState.step;
    var c = concepts[step];

    var html = '<div class="lesson-wrap">';
    html += '<div class="crumbs"><a href="#/home">学习首页</a><span>/</span><a href="#/course/' + u.subject + '">' + meta.name + '</a><span>/</span><span style="color:#dbe3f8">' + esc(u.unit.title) + "</span></div>";
    html += '<div class="lesson-head"><span class="badge violet">' + meta.emoji + " " + meta.name + " · " + GRADE_NAMES[u.grade] + '</span><h1>' + esc(u.unit.title) + "</h1><p>" + esc(u.unit.intro) + "</p></div>";

    html += '<div class="lesson-stage"><div class="lesson-card">' +
      '<span class="lesson-step">知识卡片 ' + (step + 1) + " / " + concepts.length + "</span>" +
      "<h2>" + esc(c.h) + "</h2>" +
      '<p class="lead">' + esc(c.t) + "</p>" +
      '<div class="lesson-tip">💡 先读一遍，用自己的话复述这个知识点，再进入练习效果更好。</div>' +
      "</div>";

    html += '<div class="lesson-nav">' +
      '<button class="btn btn-ghost btn-sm" data-step="prev"' + (step === 0 ? " disabled" : "") + ">← 上一步</button>" +
      '<div class="lesson-dots">' + concepts.map(function (_, i) {
        return '<i class="' + (i === step ? "on" : "") + '" data-jump="' + i + '"></i>';
      }).join("") + "</div>" +
      (step < concepts.length - 1
        ? '<button class="btn btn-primary btn-sm" data-step="next">下一步 →</button>'
        : '<a class="btn btn-primary btn-sm" href="#/quiz/' + id + '">进入练习 →</a>') +
      "</div>";

    html += '<div class="panel lesson-map"><h3>本单元知识地图</h3><p class="sub">点击要点可快速跳转</p><div class="map-list">' +
      concepts.map(function (x, i) {
        return '<button class="map-row' + (i === step ? " on" : "") + '" data-jump="' + i + '">' +
          '<span class="n">' + String(i + 1).padStart(2, "0") + "</span>" +
          "<span><b>" + esc(x.h) + "</b><small>" + esc(x.t) + "</small></span></button>";
      }).join("") + "</div></div>";

    html += '<div class="lesson-actions"><a class="btn btn-primary" href="#/quiz/' + id + '">开始练习（' + u.unit.questions.length + " 题）</a>" +
      '<a class="btn btn-ghost" href="#/course/' + u.subject + '">返回课程</a></div>';
    html += "</div>";

    document.getElementById("view").innerHTML = html;
    bindView();
  }

  /* ---------------- 练习 ---------------- */
  function shuffled(arr) {
    var a = arr.slice();
    for (var i = a.length - 1; i > 0; i--) {
      var j = Math.floor(Math.random() * (i + 1));
      var t = a[i]; a[i] = a[j]; a[j] = t;
    }
    return a;
  }
  function startQuiz(id) {
    var u = getUnit(id);
    if (!u) return null;
    var questions = u.unit.questions.map(function (q) {
      if (isFill(q)) {
        return { type: "fill", text: q.text, options: [], answer: q.answer, explain: q.explain };
      }
      var order = shuffled([0, 1, 2, 3].slice(0, q.options.length));
      return {
        type: "choice",
        text: q.text,
        options: order.map(function (i) { return q.options[i]; }),
        answer: order.indexOf(q.answer),
        explain: q.explain
      };
    });
    return { unitId: id, unit: u, questions: questions, idx: 0, correct: 0, selected: null, fillValue: "", answered: false, done: false };
  }

  function renderQuiz(id) {
    if (!quiz || quiz.unitId !== id || quiz.done) quiz = startQuiz(id);
    if (!quiz) { location.hash = "#/home"; return; }
    drawQuiz();
  }

  function drawQuiz() {
    var u = quiz.unit;
    var q = quiz.questions[quiz.idx];
    var meta = SUBJECTS[u.subject];
    var total = quiz.questions.length;
    var pct = Math.round(quiz.idx / total * 100);

    var fill = isFill(q);
    var html = '<div class="quiz-wrap">';
    html += '<div class="quiz-top"><div class="title">' + meta.emoji + " " + esc(u.unit.title) + '</div><div class="count">第 ' + (quiz.idx + 1) + " / " + total + " 题 · 答对 " + quiz.correct + "</div></div>";
    html += '<div class="quiz-progress"><i style="width:' + pct + '%"></i></div>';

    html += '<div class="question-card">' +
      '<div class="question-tag">' + meta.name + " · " + (fill ? "填空题" : "单项选择") + '</div>' +
      '<div class="question-text">' + (fill ? fillQuizHTML(q) : esc(q.text)) + "</div>";
    if (!fill) {
      html += '<div class="options">' +
        q.options.map(function (opt, i) {
          var cls = "option";
          if (quiz.answered) {
            if (i === q.answer) cls += " correct";
            else if (i === quiz.selected) cls += " wrong";
            else cls += " dim";
          }
          return '<button class="' + cls + '" data-opt="' + i + '"' + (quiz.answered ? " disabled" : "") + ">" +
            '<span class="key">' + LETTERS[i] + "</span><span>" + esc(opt) + "</span></button>";
        }).join("") +
        "</div>";
    }

    if (quiz.answered) {
      var ok = fill ? fillCorrect(q, quiz.fillValue) : (quiz.selected === q.answer);
      var rightTxt = fill ? fillDisplayAnswer(q) : LETTERS[q.answer];
      html += '<div class="feedback ' + (ok ? "ok" : "no") + '">' +
        "<b>" + (ok ? "✅ 回答正确" : "❌ 答错了，正确答案是 " + rightTxt) + "</b>" +
        '<span class="exp">' + esc(q.explain) + "</span></div>";
    }

    html += "</div>";

    html += '<div class="quiz-foot">';
    if (!quiz.answered) {
      html += '<button class="btn btn-ghost btn-sm" data-quit="1">退出练习</button>';
      if (fill) html += '<button class="btn btn-primary" data-fill-submit="1">提交答案</button>';
    } else {
      html += '<button class="btn btn-primary" data-next="1">' + (quiz.idx < total - 1 ? "下一题 →" : "查看结果 →") + "</button>";
    }
    html += "</div></div>";

    document.getElementById("view").innerHTML = html;
    bindView();

    if (!quiz.answered && fill) {
      var fi = document.querySelector("[data-fill-input]");
      if (fi) { fi.focus(); fi.value = quiz.fillValue || ""; }
    }
    if (quiz.answered) {
      var fb = document.querySelector(".feedback");
      if (fb) fb.scrollIntoView({ behavior: "smooth", block: "nearest" });
    }
  }

  function answerQuestion(i) {
    if (quiz.answered) return;
    quiz.selected = i;
    quiz.answered = true;
    if (i === quiz.questions[quiz.idx].answer) quiz.correct += 1;
    drawQuiz();
  }

  function submitFill() {
    if (!quiz || quiz.answered) return;
    var q = quiz.questions[quiz.idx];
    if (!isFill(q)) return;
    var input = document.querySelector("[data-fill-input]");
    var val = input ? input.value : "";
    quiz.fillValue = val;
    quiz.selected = null;
    quiz.answered = true;
    if (fillCorrect(q, val)) quiz.correct += 1;
    drawQuiz();
  }

  function nextQuestion() {
    if (!quiz.answered) return;
    if (quiz.idx < quiz.questions.length - 1) {
      quiz.idx += 1;
      quiz.selected = null;
      quiz.fillValue = "";
      quiz.answered = false;
      drawQuiz();
    } else {
      finishQuiz();
    }
  }

  function finishQuiz() {
    var total = quiz.questions.length;
    var correct = quiz.correct;
    var score = Math.round(correct / total * 100);
    var stars = score === 100 ? 3 : score >= 80 ? 2 : score >= 60 ? 1 : 0;
    var gained = correct * 10 + 20 + (score === 100 ? 40 : 0);
    var id = quiz.unitId;
    var u = quiz.unit;
    var old = rec(id);
    var best = Math.max(old.best, score);
    var isPB = score > old.best;

    userData.units[id] = {
      completed: true,
      best: best,
      stars: Math.max(old.stars, stars),
      attempts: old.attempts + 1,
      lastAt: todayKey()
    };
    userData.xp += gained;
    if (score === 100) userData.perfects += 1;
    addActivity(total);
    markStudy();
    var newly = checkAchievements();
    saveData();

    lastResult = {
      unitId: id,
      subject: u.subject,
      unitTitle: u.unit.title,
      total: total,
      correct: correct,
      score: score,
      stars: stars,
      gained: gained,
      best: best,
      isPB: isPB,
      achievements: newly
    };
    quiz.done = true;
    location.hash = "#/result";
  }

  /* ---------------- 结果页 ---------------- */
  function renderResult() {
    if (!lastResult) { location.hash = "#/home"; return; }
    var r = lastResult;
    var meta = SUBJECTS[r.subject];
    var title, emoji, sub;
    if (r.score === 100) { title = "完美通关！"; emoji = "🏆"; sub = "全部答对，这个单元的知识点你已经掌握啦。"; }
    else if (r.score >= 80) { title = "表现出色"; emoji = "🎯"; sub = "掌握得不错，再复习一遍就能冲击满分。"; }
    else if (r.score >= 60) { title = "继续加油"; emoji = "💪"; sub = "基础已经打稳，回到知识卡片再巩固一下吧。"; }
    else { title = "再试一次"; emoji = "🌱"; sub = "每个学霸都从错题开始，先复习知识点再来。"; }

    var html = '<div class="result-wrap"><div class="result-card">' +
      '<span class="result-emoji">' + emoji + "</span>" +
      "<h1>" + title + "</h1>" +
      '<p class="sub">' + meta.name + " · " + esc(r.unitTitle) + " · " + sub + "</p>" +
      '<div class="score-ring">' + ringSVG(r.score, 176, 12, "ringResult") +
      '<div class="score-center"><b>' + r.score + '</b><span>得分</span></div></div>' +
      '<div class="result-stars">' + [0, 1, 2].map(function (i) {
        return '<span class="' + (i < r.stars ? "on" : "off") + '">★</span>';
      }).join("") + "</div>" +
      '<div class="result-grid">' +
      '<div class="result-cell"><b>' + r.correct + " / " + r.total + "</b><span>答对题数</span></div>" +
      '<div class="result-cell"><b>+' + r.gained + '</b><span>获得 XP</span></div>' +
      '<div class="result-cell"><b>' + r.best + '</b><span>历史最佳</span></div>' +
      "</div>";

    if (r.achievements && r.achievements.length) {
      html += '<div class="unlocked"><div class="u-title">🎉 解锁新成就</div><ul>' +
        r.achievements.map(function (a) {
          return "<li><span>" + a.emoji + "</span><span>" + a.name + " · " + a.desc + "</span></li>";
        }).join("") + "</ul></div>";
    }

    html += '<div class="result-actions">' +
      '<a class="btn btn-primary" href="#/quiz/' + r.unitId + '">再练一次</a>' +
      '<a class="btn btn-ghost" href="#/course/' + r.subject + '">返回课程</a>' +
      '<a class="btn btn-soft" href="#/progress">查看进度</a>' +
      "</div></div></div>";

    document.getElementById("view").innerHTML = html;
    bindView();
    if (r.stars >= 2) launchConfetti();
    if (r.achievements && r.achievements.length) {
      r.achievements.forEach(function (a) {
        toast(a.emoji, "解锁成就：" + a.name, a.desc);
      });
    }
  }

  /* ---------------- 进度页 ---------------- */
  function renderProgress() {
    var grade = currentUser.grade;
    var gs = gradeStat(grade);
    var subjects = gradeSubjects(grade);

    var html = '<h1 class="page-title">学习进度</h1><p class="page-sub">' + GRADE_NAMES[grade] + " · 数据实时同步到你的学习档案</p>";

    html += '<section class="overview"><div class="overview-ring">' + ringSVG(gs.pct, 168, 12, "ringOverview") +
      '<div class="ring-center"><b>' + gs.pct + '%</b><span>本年级完成度</span></div></div>' +
      '<div class="overview-right"><h2>你已完成 ' + gs.done + " / " + gs.total + " 个单元</h2>" +
      "<p>" + (gs.pct >= 100 ? "太棒了，本年级课程全部完成！可以去复习巩固或切换更高年级。" : "保持每天一小步，完成度会稳步提升。") + "</p>" +
      '<div class="mini-stats">' +
      '<div class="mini-stat"><b>' + totalCompleted() + '</b><span>累计完成单元</span></div>' +
      '<div class="mini-stat"><b>' + userData.xp + '</b><span>累计 XP</span></div>' +
      '<div class="mini-stat"><b>' + userData.achievements.length + '</b><span>已获成就</span></div>' +
      '<div class="mini-stat"><b>' + userData.streak + '</b><span>连续学习天数</span></div>' +
      "</div></div></section>";

    html += '<div class="section-head"><div><h2>学科进度</h2><p>' + GRADE_NAMES[grade] + "各学科完成情况</p></div></div>";
    html += '<div class="track-list">';
    subjects.forEach(function (s) {
      var meta = SUBJECTS[s];
      var st = subjectStat(grade, s);
      html += '<div class="track-row" style="--tg:' + meta.grad + '">' +
        '<div class="track-name"><span>' + meta.emoji + "</span>" + meta.name + "</div>" +
        '<div class="progress-bar"><i style="width:' + st.pct + '%"></i></div>' +
        '<div class="track-pct">' + st.done + "/" + st.total + " · " + st.pct + "%</div></div>";
    });
    html += "</div>";

    html += '<div class="section-head"><div><h2>近 14 天学习活跃度</h2><p>柱高代表当天完成的练习题数量</p></div></div>';
    html += '<div class="panel"><div class="activity" id="activityChart">' + activityHTML() + "</div></div>";

    html += '<div class="section-head"><div><h2>成就墙</h2><p>已解锁 ' + userData.achievements.length + " / " + ACHIEVEMENTS.length + " 枚徽章</p></div></div>";
    html += '<div class="ach-grid">';
    ACHIEVEMENTS.forEach(function (def) {
      var got = userData.achievements.filter(function (a) { return a.id === def.id; })[0];
      html += '<div class="ach-card ' + (got ? "on" : "locked") + '">' +
        '<div class="ach-e">' + (got ? def.emoji : "🔒") + "</div>" +
        "<div><strong>" + def.name + "</strong><small>" + def.desc + "</small>" +
        (got ? '<span class="ach-date">' + fmtDate(got.date) + " 解锁</span>" : "") +
        "</div></div>";
    });
    html += "</div>";

    document.getElementById("view").innerHTML = html;
    bindView();
  }
  function activityHTML() {
    var max = 1;
    var days = [];
    for (var i = 13; i >= 0; i--) {
      var key = dateKey(daysAgo(i));
      var v = userData.activity[key] || 0;
      if (v > max) max = v;
      days.push({ key: key, v: v, d: daysAgo(i) });
    }
    return days.map(function (x) {
      var h = x.v === 0 ? 4 : Math.max(8, Math.round(x.v / max * 100));
      var label = (x.d.getMonth() + 1) + "/" + x.d.getDate();
      return '<div class="act-col" title="' + label + " · " + x.v + ' 题">' +
        '<div class="act-bar-wrap"><div class="act-bar ' + (x.v === 0 ? "zero" : "") + '" style="height:' + h + '%"></div></div>' +
        "<span>" + label + "</span></div>";
    }).join("");
  }

  /* ---------------- 我的 ---------------- */
  function renderProfile() {
    var lv = levelInfo(userData.xp);
    var html = '<h1 class="page-title">我的</h1><p class="page-sub">管理学习档案与偏好设置</p>';

    html += '<section class="profile-head">' +
      '<div class="profile-avatar">' + esc(initial(currentUser.name)) + "</div>" +
      "<div><h1>" + esc(currentUser.name) + "</h1><p>" + esc(currentUser.email) + "</p>" +
      '<div class="profile-tags"><span class="badge violet">' + GRADE_NAMES[currentUser.grade] + '</span><span class="badge amber">Lv.' + lv.level + '</span><span class="badge">加入于 ' + fmtDate(currentUser.createdAt || todayKey()) + "</span></div></div>" +
      '<div style="margin-left:auto"><a class="btn btn-ghost btn-sm" href="#/progress">查看学习报告</a></div></section>';

    html += '<div class="profile-grid">';

    html += '<div class="panel"><h3>学习档案</h3><p class="sub">你的全部学习数据</p>' +
      settingRow("累计经验", userData.xp + " XP") +
      settingRow("完成单元", totalCompleted() + " 个") +
      settingRow("连续学习", userData.streak + " 天") +
      settingRow("满分次数", userData.perfects + " 次") +
      settingRow("已获成就", userData.achievements.length + " / " + ACHIEVEMENTS.length) +
      "</div>";

    html += '<div class="panel"><h3>账户设置</h3><p class="sub">调整年级或管理数据</p>' +
      '<div class="setting-row"><div><strong>当前年级</strong><small>切换后课程与推荐会同步更新</small></div>' +
      '<button class="btn btn-soft btn-sm" data-action="open-grade">' + GRADE_NAMES[currentUser.grade] + " ▾</button></div>" +
      '<div class="setting-row"><div><strong>学习进度</strong><small>清空后 XP、进度和成就将重置</small></div>' +
      '<button class="btn btn-danger btn-sm" data-action="reset">重置进度</button></div>' +
      '<div class="setting-row danger-zone"><div><strong>退出登录</strong><small>数据会保存在本设备，下次可继续</small></div>' +
      '<button class="btn btn-ghost btn-sm" data-action="logout">退出登录</button></div>' +
      "</div>";

    html += "</div>";
    document.getElementById("view").innerHTML = html;
    bindView();
  }
  function settingRow(label, value) {
    return '<div class="setting-row"><div><strong>' + label + "</strong></div><div>" + value + "</div></div>";
  }

  /* ---------------- 试卷导出 ---------------- */
  var RANGES = [{ id: "grade", label: "本年级" }, { id: "below", label: "本年级及以下" }, { id: "all", label: "全部年级" }];
  var COUNTS = [20, 30, 40, 50];
  var TYPES = [{ id: "all", label: "全部题型" }, { id: "choice", label: "选择题" }, { id: "fill", label: "填空题" }];

  function typeLabel(t) {
    for (var i = 0; i < TYPES.length; i++) if (TYPES[i].id === t) return TYPES[i].label;
    return "全部题型";
  }

  function rangeLabel(r) {
    for (var i = 0; i < RANGES.length; i++) if (RANGES[i].id === r) return RANGES[i].label;
    return "本年级";
  }
  function exportGrades(range, grade) {
    var list = [], i;
    if (range === "grade") return [grade];
    if (range === "below") { for (i = 1; i <= grade; i++) list.push(i); return list; }
    for (i = 1; i <= 9; i++) list.push(i);
    return list;
  }
  function exportAvailableSubjects(grade, range) {
    var found = [];
    exportGrades(range, grade).forEach(function (g) {
      gradeSubjects(g).forEach(function (s) { if (found.indexOf(s) === -1) found.push(s); });
    });
    return SUBJECT_ORDER.filter(function (s) { return found.indexOf(s) >= 0; });
  }
  function buildBankPool(grade, range, subjects) {
    var pool = [];
    exportGrades(range, grade).forEach(function (g) {
      subjects.forEach(function (s) {
        var course = courseOf(g, s);
        if (!course) return;
        course.units.forEach(function (u) {
          u.questions.forEach(function (q) {
            pool.push({ grade: g, subject: s, unitTitle: u.title, type: q.type || "choice", text: q.text, options: q.options, answer: q.answer, explain: q.explain });
          });
        });
      });
    });
    return pool;
  }
  function buildGeneratedPool(grade, range, subjects) {
    var pool = [];
    if (!window.GENERATOR) return pool;
    var grades = exportGrades(range, grade);
    var perGrade = Math.max(12, Math.ceil(120 / grades.length));
    grades.forEach(function (g) {
      subjects.forEach(function (s) {
        if (!courseOf(g, s)) return;
        window.GENERATOR.generate(g, s, perGrade).forEach(function (q) {
          pool.push({ grade: g, subject: s, unitTitle: "智能生成", type: q.type || "choice", text: q.text, options: q.options, answer: q.answer, explain: q.explain });
        });
      });
    });
    return pool;
  }
  function dedupePool(list) {
    var seen = {}, out = [];
    list.forEach(function (q) {
      var key = q.subject + "|" + q.text;
      if (seen[key]) return;
      seen[key] = 1;
      out.push(q);
    });
    return out;
  }
  function combinedExportPool(cfg) {
    var bank = cfg.source === "gen" ? [] : buildBankPool(cfg.grade, cfg.range, cfg.subjects);
    var gen = cfg.source === "bank" ? [] : buildGeneratedPool(cfg.grade, cfg.range, cfg.subjects);
    var pool = dedupePool(bank.concat(gen));
    if (cfg.qtype && cfg.qtype !== "all") {
      pool = pool.filter(function (q) { return (q.type || "choice") === cfg.qtype; });
    }
    return pool;
  }
  function defaultExportConfig() {
    return {
      grade: currentUser.grade,
      range: "grade",
      subjects: gradeSubjects(currentUser.grade).slice(),
      count: 20,
      source: "mix",
      qtype: "all",
      withAnswers: true
    };
  }

  function generateExportPaper() {
    var cfg = exportConfig;
    var pool = combinedExportPool(cfg);
    if (pool.length < cfg.count) {
      toast("⚠️", "题目数量不足", "请扩大出题范围、增加学科或减少题量");
      return;
    }
    var groups = {};
    pool.forEach(function (q) { (groups[q.subject] = groups[q.subject] || []).push(q); });
    var order = cfg.subjects.filter(function (s) { return groups[s] && groups[s].length; });
    Object.keys(groups).forEach(function (s) { groups[s] = shuffled(groups[s]); });

    var picked = [];
    while (picked.length < cfg.count) {
      var added = false;
      for (var k = 0; k < order.length && picked.length < cfg.count; k++) {
        var g = groups[order[k]];
        if (g.length) { picked.push(g.shift()); added = true; }
      }
      if (!added) break;
    }

    var finalQs = picked.map(function (q) {
      if (q.type === "fill") {
        return {
          type: "fill", grade: q.grade, subject: q.subject, unitTitle: q.unitTitle,
          text: q.text, options: [], answer: q.answer, explain: q.explain
        };
      }
      var idx = shuffled(q.options.map(function (_, i) { return i; }));
      return {
        type: "choice", grade: q.grade, subject: q.subject, unitTitle: q.unitTitle,
        text: q.text,
        options: idx.map(function (i) { return q.options[i]; }),
        answer: idx.indexOf(q.answer),
        explain: q.explain
      };
    });

    var sections = [], n = 0;
    order.forEach(function (s) {
      var qs = finalQs.filter(function (q) { return q.subject === s; });
      if (!qs.length) return;
      qs.forEach(function (q) { n += 1; q.n = n; });
      sections.push({ subject: s, questions: qs });
    });

    var now = new Date();
    exportPaper = {
      grade: cfg.grade,
      total: n,
      title: GRADE_NAMES[cfg.grade] + " " + (cfg.qtype === "all" ? "综合练习卷" : typeLabel(cfg.qtype) + "专项练习卷"),
      subtitle: "出题范围：" + rangeLabel(cfg.range) + " · 学科：" + order.map(function (s) { return SUBJECTS[s].name; }).join("、") + " · 题型：" + typeLabel(cfg.qtype),
      dateText: now.getFullYear() + "年" + (now.getMonth() + 1) + "月" + now.getDate() + "日",
      sections: sections
    };
    toast("📄", "试卷已生成", "共 " + n + " 道题，可导出 PDF");
  }

  function paperHTML(paper) {
    var hasFill = paper.sections.some(function (sec) {
      return sec.questions.some(function (q) { return q.type === "fill"; });
    });
    var hasChoice = paper.sections.some(function (sec) {
      return sec.questions.some(function (q) { return q.type !== "fill"; });
    });
    var sectionsHTML = paper.sections.map(function (sec, si) {
      var meta = SUBJECTS[sec.subject];
      var qs = sec.questions.map(function (q) {
        var body;
        if (q.type === "fill") {
          body = '<div class="q-title"><span class="q-num">' + q.n + ".</span><span>" + fillPaperHTML(q) + "</span></div>";
        } else {
          var opts = q.options.map(function (opt, i) {
            return '<span class="q-opt"><b>' + LETTERS[i] + ".</b> " + esc(opt) + "</span>";
          }).join("");
          body = '<div class="q-title"><span class="q-num">' + q.n + ".</span><span>" + esc(q.text) + "</span></div>" +
            '<div class="q-options">' + opts + "</div>";
        }
        return '<div class="q-item">' + body + "</div>";
      }).join("");
      return '<section class="paper-section"><h2><span class="sec-no">' + (si + 1) + "</span>" + meta.name + "（共 " + sec.questions.length + " 题）</h2>" + qs + "</section>";
    }).join("");

    var answersHTML = "";
    if (exportConfig.withAnswers) {
      var multiSec = paper.sections.length > 1;
      answersHTML = '<section class="paper-answers"><div class="paper-answers-head"><h2>参考答案与解析</h2><p>' + esc(paper.title) + " · 共 " + paper.total + " 题</p></div>" +
        paper.sections.map(function (sec) {
          var rows = sec.questions.map(function (q) {
            var key = q.type === "fill" ? esc(fillDisplayAnswer(q)) : LETTERS[q.answer];
            return '<div class="answer-block"><span class="a-num">' + q.n + '.</span><span class="a-key">' + key + '</span><span class="a-exp">' + esc(q.explain) + "</span></div>";
          }).join("");
          var head = multiSec ? "<h3>" + SUBJECTS[sec.subject].name + "</h3>" : "";
          return '<div class="paper-answer-group">' + head + rows + "</div>";
        }).join("") + "</section>";
    }

    var noteText;
    if (hasFill && hasChoice) {
      noteText = "说明：本卷共 " + paper.total + " 道题，含填空题与选择题。填空题请在横线上写出答案；选择题请将正确选项的字母填写在题号后。建议限时完成，做完后对照答案订正。";
    } else if (hasFill) {
      noteText = "说明：本卷共 " + paper.total + " 道填空题，请在每个横线上写出答案。建议限时完成，做完后对照答案订正。";
    } else {
      noteText = "说明：本卷共 " + paper.total + " 道单项选择题，请将正确选项的字母填写在题号后。建议限时完成，做完后对照答案订正。";
    }

    return '<article class="paper">' +
      '<header class="paper-head"><div class="paper-brand">启明学堂 · QIMING ACADEMY</div>' +
      '<h1 class="paper-title">' + esc(paper.title) + "</h1>" +
      '<div class="paper-meta">' + esc(paper.subtitle) + " · 共 " + paper.total + " 题</div>" +
      '<div class="paper-exam">考试时间：40 分钟　　满分：100 分</div></header>' +
      '<div class="paper-info"><span>姓名：</span><span>班级：</span><span>日期：</span><span>得分：</span></div>' +
      '<p class="paper-note">' + noteText + "</p>" +
      sectionsHTML +
      '<div class="paper-foot">启明学堂 · 让每一次学习都看得见成长</div>' +
      answersHTML +
      "</article>";
  }

  function renderExport() {
    if (!exportConfig) exportConfig = defaultExportConfig();
    if (!exportConfig.source) exportConfig.source = "mix";
    var cfg = exportConfig;
    var available = exportAvailableSubjects(cfg.grade, cfg.range);
    var subjects = cfg.subjects.filter(function (s) { return available.indexOf(s) >= 0; });
    if (!subjects.length) { subjects = gradeSubjects(cfg.grade).filter(function (s) { return available.indexOf(s) >= 0; }); }
    cfg.subjects = subjects;
    var availCount = combinedExportPool(cfg).length;
    var canGenerate = cfg.subjects.length > 0 && availCount >= cfg.count;
    var basePool = combinedExportPool({ grade: cfg.grade, range: cfg.range, subjects: cfg.subjects, source: cfg.source, qtype: "all" });
    var nChoice = 0, nFill = 0;
    basePool.forEach(function (q) { if ((q.type || "choice") === "fill") nFill++; else nChoice++; });

    var html = '<div class="export-head"><span class="badge amber">📄 PDF 组卷</span>' +
      '<h1 class="page-title" style="margin-top:10px">练习题导出</h1>' +
      '<p class="page-sub">按年级、学科与题型随机抽题，自动排版为 A4 试卷；点击导出后在打印窗口选择“另存为 PDF”。</p></div>';

    html += '<section class="export-settings"><div class="exp-row"><span class="exp-label">年级</span>' +
      '<select id="expGrade" class="exp-select">' +
      Object.keys(GRADE_NAMES).map(function (g) {
        return '<option value="' + g + '"' + (Number(g) === cfg.grade ? " selected" : "") + ">" + GRADE_NAMES[g] + "</option>";
      }).join("") + "</select>" +
      '<span class="exp-hint">账号年级：' + GRADE_NAMES[currentUser.grade] + "</span></div>";

    html += '<div class="exp-row"><span class="exp-label">出题范围</span><div class="seg">' +
      RANGES.map(function (r) {
        return '<button data-exp-range="' + r.id + '" class="' + (cfg.range === r.id ? "on" : "") + '">' + r.label + "</button>";
      }).join("") + "</div></div>";

    html += '<div class="exp-row"><span class="exp-label">题目来源</span><div class="seg">' +
      '<button data-exp-source="bank" class="' + (cfg.source === "bank" ? "on" : "") + '">题库精选</button>' +
      '<button data-exp-source="gen" class="' + (cfg.source === "gen" ? "on" : "") + '">智能生成</button>' +
      '<button data-exp-source="mix" class="' + (cfg.source === "mix" ? "on" : "") + '">混合出题</button>' +
      "</div><span class=\"exp-hint\">" +
      (cfg.source === "bank" ? "只从教材题库抽取" : cfg.source === "gen" ? "按规则实时生成新题与新答案" : "题库与智能生成题混合抽取") +
      "</span></div>";

    html += '<div class="exp-row"><span class="exp-label">题型</span><div class="seg">' +
      TYPES.map(function (t) {
        return '<button data-exp-qtype="' + t.id + '" class="' + (cfg.qtype === t.id ? "on" : "") + '">' + t.label + "</button>";
      }).join("") + "</div>" +
      '<span class="exp-hint">当前范围：选择题 ' + nChoice + " 道 · 填空题 " + nFill + " 道</span></div>";

    html += '<div class="exp-row"><span class="exp-label">学科</span><div class="chips">' +
      SUBJECT_ORDER.map(function (s) {
        var on = cfg.subjects.indexOf(s) >= 0;
        var usable = available.indexOf(s) >= 0;
        return '<button class="chip' + (on ? " on" : "") + '" data-exp-subject="' + s + '"' + (usable ? "" : " disabled") + ">" +
          SUBJECTS[s].emoji + " " + SUBJECTS[s].name + "</button>";
      }).join("") + "</div></div>";

    html += '<div class="exp-row"><span class="exp-label">题量</span><div class="seg">' +
      COUNTS.map(function (c) {
        return '<button data-exp-count="' + c + '" class="' + (cfg.count === c ? "on" : "") + '"' + (availCount < c ? " disabled" : "") + ">" + c + " 题</button>";
      }).join("") + "</div>" +
      '<span class="exp-hint">当前选择可抽取 <b style="color:#c4b8ff">' + availCount + "</b> 道题" + (availCount < 50 ? "，可扩大出题范围" : "") + "</span></div>";

    html += '<div class="exp-row"><span class="exp-label">答案解析</span><div class="seg">' +
      '<button data-exp-answers="1" class="' + (cfg.withAnswers ? "on" : "") + '">附答案解析</button>' +
      '<button data-exp-answers="0" class="' + (!cfg.withAnswers ? "on" : "") + '">仅试卷</button></div></div>';

    html += '<div class="exp-actions"><button class="btn btn-primary" data-exp-action="generate"' + (canGenerate ? "" : " disabled") + ">生成试卷</button>" +
      '<span class="exp-hint">' + (canGenerate ? "生成后可预览、换题并导出" : "当前题量超出可选题目，请扩大范围或减少题量") + "</span></div>";
    html += "</section>";

    if (exportPaper) {
      html += '<div class="export-toolbar"><span class="badge green">✓ 已生成 ' + exportPaper.total + " 道题</span>" +
        '<span class="exp-hint">导出时在打印窗口选择“另存为 PDF”</span><span class="grow"></span>' +
        '<button class="btn btn-ghost btn-sm" data-exp-action="regen">换一组</button>' +
        '<button class="btn btn-primary btn-sm" data-exp-action="print">导出 PDF</button></div>';
      html += '<div id="paperArea" class="paper-area">' + paperHTML(exportPaper) + "</div>";
    }

    document.getElementById("view").innerHTML = html;
    bindView();
  }

  function printExportPaper() {
    if (!exportPaper) return;
    var previous = document.title;
    document.title = exportPaper.title + " " + exportPaper.dateText;
    try { window.print(); } catch (e) {}
    setTimeout(function () { document.title = previous; }, 800);
  }

  function bindExportControls(view) {
    var gradeSel = document.getElementById("expGrade");
    if (gradeSel) {
      gradeSel.addEventListener("change", function () {
        exportConfig.grade = Number(gradeSel.value);
        var available = exportAvailableSubjects(exportConfig.grade, exportConfig.range);
        exportConfig.subjects = gradeSubjects(exportConfig.grade).filter(function (s) { return available.indexOf(s) >= 0; });
        exportPaper = null;
        renderExport();
      });
    }

    view.querySelectorAll("[data-exp-range]").forEach(function (el) {
      el.addEventListener("click", function () {
        exportConfig.range = el.getAttribute("data-exp-range");
        var available = exportAvailableSubjects(exportConfig.grade, exportConfig.range);
        exportConfig.subjects = exportConfig.subjects.filter(function (s) { return available.indexOf(s) >= 0; });
        if (!exportConfig.subjects.length) {
          exportConfig.subjects = gradeSubjects(exportConfig.grade).filter(function (s) { return available.indexOf(s) >= 0; });
        }
        exportPaper = null;
        renderExport();
      });
    });

    view.querySelectorAll("[data-exp-source]").forEach(function (el) {
      el.addEventListener("click", function () {
        exportConfig.source = el.getAttribute("data-exp-source");
        exportPaper = null;
        renderExport();
      });
    });

    view.querySelectorAll("[data-exp-qtype]").forEach(function (el) {
      el.addEventListener("click", function () {
        exportConfig.qtype = el.getAttribute("data-exp-qtype");
        exportPaper = null;
        renderExport();
      });
    });

    view.querySelectorAll("[data-exp-subject]").forEach(function (el) {
      el.addEventListener("click", function () {
        var s = el.getAttribute("data-exp-subject");
        var idx = exportConfig.subjects.indexOf(s);
        if (idx >= 0) {
          if (exportConfig.subjects.length === 1) { toast("提示", "至少保留一个学科", "试卷需要包含题目"); return; }
          exportConfig.subjects.splice(idx, 1);
        } else {
          exportConfig.subjects.push(s);
          exportConfig.subjects = SUBJECT_ORDER.filter(function (x) { return exportConfig.subjects.indexOf(x) >= 0; });
        }
        exportPaper = null;
        renderExport();
      });
    });

    view.querySelectorAll("[data-exp-count]").forEach(function (el) {
      el.addEventListener("click", function () {
        if (el.disabled) return;
        exportConfig.count = Number(el.getAttribute("data-exp-count"));
        exportPaper = null;
        renderExport();
      });
    });

    view.querySelectorAll("[data-exp-answers]").forEach(function (el) {
      el.addEventListener("click", function () {
        exportConfig.withAnswers = el.getAttribute("data-exp-answers") === "1";
        renderExport();
      });
    });

    view.querySelectorAll("[data-exp-action]").forEach(function (el) {
      el.addEventListener("click", function () {
        var action = el.getAttribute("data-exp-action");
        if (action === "generate" || action === "regen") { generateExportPaper(); renderExport(); }
        else if (action === "print") printExportPaper();
      });
    });
  }

  /* ---------------- 路由 ---------------- */
  function route() {
    if (!currentUser) { showAuth(); return; }
    showApp();
    var raw = (location.hash || "#/home").replace(/^#\/?/, "");
    var parts = raw.split("/").filter(Boolean);
    var page = parts[0] || "home";
    updateChrome(page);

    if (page !== "lesson") window.scrollTo({ top: 0, behavior: "instant" in document.documentElement.style ? "instant" : "auto" });

    switch (page) {
      case "home": renderHome(); break;
      case "course": renderCourse(parts[1]); break;
      case "lesson": renderLesson(parts[1]); break;
      case "quiz": renderQuiz(parts[1]); break;
      case "result": renderResult(); break;
      case "export": renderExport(); break;
      case "progress": renderProgress(); break;
      case "profile": renderProfile(); break;
      default: renderHome();
    }
  }

  /* ---------------- 事件绑定 ---------------- */
  function bindView() {
    var view = document.getElementById("view");

    view.querySelectorAll(".unit-item").forEach(function (el) {
      el.addEventListener("click", function () {
        location.hash = "#/lesson/" + el.getAttribute("data-unit");
      });
    });

    view.querySelectorAll("[data-step]").forEach(function (el) {
      el.addEventListener("click", function () {
        var action = el.getAttribute("data-step");
        var u = getUnit(lessonState.unitId);
        if (!u) return;
        if (action === "prev" && lessonState.step > 0) lessonState.step -= 1;
        else if (action === "next" && lessonState.step < u.unit.concepts.length - 1) lessonState.step += 1;
        else if (action === "quiz") { location.hash = "#/quiz/" + lessonState.unitId; return; }
        renderLesson(lessonState.unitId, true);
      });
    });

    view.querySelectorAll("[data-jump]").forEach(function (el) {
      el.addEventListener("click", function () {
        lessonState.step = Number(el.getAttribute("data-jump"));
        renderLesson(lessonState.unitId, true);
      });
    });

    view.querySelectorAll("[data-opt]").forEach(function (el) {
      el.addEventListener("click", function () {
        answerQuestion(Number(el.getAttribute("data-opt")));
      });
    });

    var fillSubmit = view.querySelector("[data-fill-submit]");
    if (fillSubmit) fillSubmit.addEventListener("click", submitFill);
    var fillInput = view.querySelector("[data-fill-input]");
    if (fillInput) {
      fillInput.addEventListener("keydown", function (e) {
        if (e.key === "Enter") { e.preventDefault(); submitFill(); }
      });
    }

    var next = view.querySelector("[data-next]");
    if (next) next.addEventListener("click", nextQuestion);

    var quit = view.querySelector("[data-quit]");
    if (quit) quit.addEventListener("click", function () {
      if (quiz) location.hash = "#/course/" + quiz.unit.subject;
      else location.hash = "#/home";
    });

    view.querySelectorAll("[data-action]").forEach(function (el) {
      el.addEventListener("click", function () {
        var action = el.getAttribute("data-action");
        if (action === "open-grade") openGradeModal();
        else if (action === "logout") logout();
        else if (action === "reset") openResetModal();
      });
    });

    bindExportControls(view);
  }

  /* ---------------- 弹窗 ---------------- */
  function openModal(inner) {
    var root = document.getElementById("modalRoot");
    root.innerHTML = '<div class="modal-mask" id="modalMask"><div class="modal">' + inner + "</div></div>";
    var mask = document.getElementById("modalMask");
    mask.addEventListener("click", function (e) { if (e.target === mask) closeModal(); });
  }
  function closeModal() { document.getElementById("modalRoot").innerHTML = ""; }

  function openGradeModal() {
    var html = "<h3>选择当前年级</h3><p class=\"sub\">课程内容、练习与推荐会随年级变化，已有进度会保留。</p>" +
      '<div class="grade-grid">' +
      Object.keys(GRADE_NAMES).map(function (g) {
        return '<button class="grade-opt ' + (Number(g) === currentUser.grade ? "on" : "") + '" data-grade="' + g + '">' + GRADE_NAMES[g] + "</button>";
      }).join("") + "</div>" +
      '<div class="modal-actions"><button class="btn btn-ghost btn-sm" id="gradeCancel">取消</button></div>';
    openModal(html);
    document.querySelectorAll("[data-grade]").forEach(function (el) {
      el.addEventListener("click", function () {
        var grade = Number(el.getAttribute("data-grade"));
        currentUser.grade = grade;
        var users = getUsers();
        users.forEach(function (u) { if (u.id === currentUser.id) u.grade = grade; });
        saveUsers(users);
        closeModal();
        updateChrome();
        location.hash = "#/home";
        route();
        toast("🎓", "已切换到" + GRADE_NAMES[grade], "课程与推荐已更新");
      });
    });
    document.getElementById("gradeCancel").addEventListener("click", closeModal);
  }

  function openResetModal() {
    openModal("<h3>重置学习进度？</h3><p class=\"sub\">XP、单元进度、连续学习与成就都会被清空，此操作不可撤销。</p>" +
      '<div class="modal-actions"><button class="btn btn-ghost btn-sm" id="resetCancel">取消</button><button class="btn btn-danger btn-sm" id="resetOk">确认重置</button></div>');
    document.getElementById("resetCancel").addEventListener("click", closeModal);
    document.getElementById("resetOk").addEventListener("click", function () {
      userData = defaultData();
      saveData();
      closeModal();
      updateChrome();
      location.hash = "#/home";
      route();
      toast("🧹", "学习进度已重置", "可以重新开始新的旅程");
    });
  }

  /* ---------------- Toast / 彩带 ---------------- */
  function toast(emoji, title, sub) {
    var box = document.getElementById("toasts");
    var el = document.createElement("div");
    el.className = "toast";
    el.innerHTML = '<span class="te">' + emoji + "</span><div><b>" + esc(title) + "</b><small>" + esc(sub || "") + "</small></div>";
    box.appendChild(el);
    setTimeout(function () {
      el.classList.add("out");
      setTimeout(function () { el.remove(); }, 320);
    }, 3200);
  }

  function launchConfetti() {
    var layer = document.getElementById("confetti");
    var colors = ["#7c5cff", "#22d3ee", "#ff5d9e", "#fbbf24", "#34d399", "#ff8a5c"];
    for (var i = 0; i < 70; i++) {
      var p = document.createElement("div");
      p.className = "confetti-piece";
      p.style.left = Math.random() * 100 + "%";
      p.style.background = colors[i % colors.length];
      p.style.animationDuration = (2.2 + Math.random() * 1.8) + "s";
      p.style.animationDelay = (Math.random() * 0.5) + "s";
      p.style.setProperty("--x", (Math.random() * 200 - 100) + "px");
      p.style.width = (6 + Math.random() * 6) + "px";
      p.style.height = (10 + Math.random() * 8) + "px";
      layer.appendChild(p);
      (function (node) { setTimeout(function () { node.remove(); }, 4600); })(p);
    }
  }

  /* ---------------- 初始化 ---------------- */
  function initAuth() {
    var gradeSelect = document.getElementById("registerGrade");
    Object.keys(GRADE_NAMES).forEach(function (g) {
      var opt = document.createElement("option");
      opt.value = g;
      opt.textContent = GRADE_NAMES[g];
      if (Number(g) === 8) opt.selected = true;
      gradeSelect.appendChild(opt);
    });

    document.querySelectorAll(".auth-tab").forEach(function (tab) {
      tab.addEventListener("click", function () {
        var which = tab.getAttribute("data-tab");
        document.querySelectorAll(".auth-tab").forEach(function (t) { t.classList.toggle("active", t === tab); });
        document.getElementById("loginForm").classList.toggle("hidden", which !== "login");
        document.getElementById("registerForm").classList.toggle("hidden", which !== "register");
      });
    });

    document.getElementById("loginForm").addEventListener("submit", function (e) {
      e.preventDefault();
      var f = e.target;
      var btn = f.querySelector('button[type="submit"]');
      if (btn) btn.disabled = true;
      tryLogin(f.email.value, f.password.value).then(function (err) {
        document.getElementById("loginError").textContent = err;
        if (btn) btn.disabled = false;
        if (!err) f.reset();
      });
    });

    document.getElementById("registerForm").addEventListener("submit", function (e) {
      e.preventDefault();
      var f = e.target;
      var btn = f.querySelector('button[type="submit"]');
      if (btn) btn.disabled = true;
      tryRegister(f.name.value, f.email.value, f.password.value, f.grade.value).then(function (err) {
        document.getElementById("registerError").textContent = err;
        if (btn) btn.disabled = false;
        if (!err) { f.reset(); toast("🎉", "注册成功，欢迎加入", "已为你创建专属学习档案"); }
      });
    });

    document.getElementById("demoBtn").addEventListener("click", function () {
      seedDemo();
      toast("⚡", "已进入示例账号", "数据可以随时重置");
    });
  }

  function init() {
    initAuth();

    document.getElementById("gradePill").addEventListener("click", openGradeModal);
    document.getElementById("avatarBtn").addEventListener("click", function () {
      location.hash = "#/profile";
    });
    document.getElementById("levelChip").addEventListener("click", function () {
      location.hash = "#/progress";
    });

    window.addEventListener("hashchange", function () {
      if (currentUser) route();
    });

    document.addEventListener("keydown", function (e) {
      if (e.key === "Escape") closeModal();
    });

    restoreSession();
  }

  function restoreLocalSession() {
    var session = localStorage.getItem(STORE_SESSION);
    if (session) {
      var users = getUsers();
      var user = users.filter(function (u) { return u.id === session; })[0];
      if (user) { setSession(user); return; }
    }
    showAuth();
  }
  function restoreSession() {
    cloudCheck().then(function () {
      if (cloudReady && cloudToken) {
        apiFetch("/api/auth/me").then(function (r) {
          if (r && r.ok && r.user) setCloudSession(r.user, cloudToken);
          else { cloudToken = ""; localStorage.removeItem(STORE_TOKEN); restoreLocalSession(); }
        }).catch(function () { restoreLocalSession(); });
      } else {
        restoreLocalSession();
      }
    });
  }

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", init);
  else init();
})();
