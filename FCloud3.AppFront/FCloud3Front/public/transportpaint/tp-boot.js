// TransportPaint 页面共享引导脚本：身份识别 + API fetch 包装 + 全局 401 处理。
// 必须在各页面其他脚本之前以普通 <script src="tp-boot.js"></script> 方式加载（勿加 async/defer）。
//
// 身份来源（优先级从高到低）：
// 1. 宿主页面通过 postMessage 下发的请求头（iframe 嵌入场景，如 FCloud3 的 JWT）：
//    - 本脚本启动时向父窗口发送 {type:'fickit:auth-request'} 索要；
//    - 宿主回复 {type:'fickit:auth', headers:{Authorization:'Bearer ...'}}，仅保存在内存中；
//    - 收到回复前的 API 请求会被挂起排队，收到后携带 headers 放行（超时兜底按未登录放行）。
// 2. localStorage['fickit-demo-user']（独立 demo 宿主场景）：注入 X-User-* 请求头。
(function(){
  function log(){ var a = Array.prototype.slice.call(arguments); a.unshift('[tp]'); console.log.apply(console, a); }

  // ---- demo 用户（独立宿主兜底）----
  try {
    var raw = localStorage.getItem('fickit-demo-user');
    var u = raw ? JSON.parse(raw) : {};
    window.FIC_USER_ID = u.userId || u.id || null;
    window.FIC_USER_LEVEL = typeof u.userLevel === 'number' ? u.userLevel : (typeof u.level === 'number' ? u.level : null);
    window.FIC_USER_NAME = u.userName || u.name || u.username || null;
    window.FIC_USER_AVATAR_URL = u.userAvatarUrl || u.avatarUrl || null;
  } catch (e) { window.FIC_USER_ID = window.FIC_USER_LEVEL = window.FIC_USER_NAME = window.FIC_USER_AVATAR_URL = null; }

  window.API_BASE = '/fickit/transportpaint/api';
  window.STATIC_BASE = '/fickit/transportpaint/';
  // 服务器返回的运行时相对路径（如 liveries/xx.png）拼上静态基址；data:/http/绝对路径原样放行
  function assetUrl(p){return /^(data:|https?:|\/)/.test(p) ? p : window.STATIC_BASE + p}
  window.assetUrl = assetUrl;

  // ---- 宿主 postMessage 下发的请求头（仅存内存）----
  var inIframe = window.self !== window.top;
  var hostHeaders = null;        // null=尚未收到宿主回复
  var authSettled = !inIframe;   // 非 iframe 场景无需等待宿主
  var waiters = [];              // 等待中的 API 请求

  log('boot 加载', { inIframe: inIframe, demoUser: window.FIC_USER_ID != null });

  function settleAuth(reason){
    if (authSettled) return;
    authSettled = true;
    var q = waiters; waiters = [];
    log('auth 就绪（' + reason + '），放行排队请求 ' + q.length + ' 个');
    for (var i = 0; i < q.length; i++) q[i]();
  }

  if (inIframe) {
    window.addEventListener('message', function(event){
      if (event.origin !== window.location.origin) return;
      if (event.source !== window.parent) return;
      var d = event.data;
      if (!d || d.type !== 'fickit:auth') return;
      hostHeaders = (d.headers && typeof d.headers === 'object') ? d.headers : {};
      log('收到宿主身份头: ' + (Object.keys(hostHeaders).join(',') || '(空)'));
      settleAuth('宿主回复');
    });
    try {
      window.parent.postMessage({type:'fickit:auth-request'}, window.location.origin);
    } catch (e) { log('发送 fickit:auth-request 失败', e); }
    // 宿主异常时兜底：超时按未登录放行，避免页面卡死
    setTimeout(function(){ settleAuth('超时兜底'); }, 1500);
  }

  // 跳转登录：iframe 内通知宿主弹出登录，独立打开时去 demo 登录页
  window.tpGoLogin = function(){
    log('请求登录：' + (inIframe ? '通知宿主' : '跳转 /fickit-demo/'));
    if (inIframe) { try { window.parent.postMessage({type:'fickit:login'}, window.location.origin); } catch (e) {} }
    else { location.href = '/fickit-demo/'; }
  };

  // 页面间跳转：iframe 内请宿主用其路由新开标签页（新页面仍在宿主内，鉴权链路完整）；
  // 独立打开时直接 window.open 同目录相对路径。page 不带 .html，query 不带 ?（如 'local=3'）
  window.tpNav = function(page, query){
    var url = page + '.html' + (query ? '?' + query : '');
    log('请求跳转:', url, inIframe ? '(交给宿主)' : '(直接开新窗口)');
    if (inIframe) { try { window.parent.postMessage({type:'fickit:nav', page: page, query: query || ''}, window.location.origin); } catch (e) {} }
    else { window.open(url, '_blank'); }
  };

  // ---- fetch 包装：API 请求注入身份头 + 全局 401 处理 ----
  var origFetch = window.fetch;
  window.fetch = function(input, init){
    var isApi = false, isRelative = false;
    if (typeof input === 'string') {
      isApi = input.indexOf(API_BASE + '/') === 0 || input.indexOf('/api/') === 0 || input.indexOf('api/') === 0;
      isRelative = input.indexOf('http://') !== 0 && input.indexOf('https://') !== 0 && input.indexOf('//') !== 0;
    }
    var needAuth = isApi && isRelative;

    function doFetch(){
      if (needAuth) {
        init = init || {};
        var headers = init.headers || {};
        if (typeof headers === 'object' && !(headers instanceof Headers) && !headers['Authorization'] && !headers['X-User-Id']) {
          if (hostHeaders) {
            // 宿主下发的请求头（如 Authorization: Bearer ...）
            for (var k in hostHeaders) headers[k] = hostHeaders[k];
          } else {
            // 独立 demo 兜底：X-User-*
            if (window.FIC_USER_ID != null) headers['X-User-Id'] = String(window.FIC_USER_ID);
            if (window.FIC_USER_LEVEL != null) headers['X-User-Level'] = String(window.FIC_USER_LEVEL);
            if (window.FIC_USER_NAME != null) headers['X-User-Name'] = String(window.FIC_USER_NAME);
            if (window.FIC_USER_AVATAR_URL != null) headers['X-User-Avatar-Url'] = String(window.FIC_USER_AVATAR_URL);
          }
          init.headers = headers;
        }
      }
      return origFetch(input, init).then(function(r){
        if (needAuth && r.status === 401 && !window.__tpAuthRedirecting) {
          window.__tpAuthRedirecting = true;
          window.tpGoLogin();
        }
        return r;
      });
    }

    if (needAuth && !authSettled) {
      // 宿主回复到达前，挂起 API 请求排队等待
      return new Promise(function(resolve, reject){
        waiters.push(function(){ doFetch().then(resolve, reject); });
      });
    }
    return doFetch();
  };
})();
