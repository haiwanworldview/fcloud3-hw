using System.Net;
using System.Security.Cryptography;
using System.Text;
using FCloud3.Services.Etc;

namespace FCloud3.App.Services.Verification
{
    public class CaptchaIcon
    {
        public int id { get; set; }
        public string symbol { get; set; } = "";
        public string color { get; set; } = "";
        public int x { get; set; }
        public int y { get; set; }
    }

    public class CaptchaChallenge
    {
        public string type { get; set; } = "";
        public string token { get; set; } = "";
        public string instruction { get; set; } = "";
        public string? image { get; set; }
        public int width { get; set; }
        public int height { get; set; }
        public int? length { get; set; }
        public int? count { get; set; }
        public List<CaptchaIcon>? icons { get; set; }
    }

    public class HumanVerificationStatus
    {
        public bool required { get; set; }
        public int remainingSeconds { get; set; }
        /// <summary>人机验证总开关是否启用，供前端决定是否弹出验证</summary>
        public bool enabled { get; set; } = true;
    }

    public class HumanVerificationResult
    {
        public bool success { get; set; }
        public string? errmsg { get; set; }
        public HumanVerificationStatus? status { get; set; }
        public CaptchaChallenge? challenge { get; set; }
        /// <summary>验证成功后签发的一次性操作票据，用于登录、注册等敏感操作</summary>
        public string? ticket { get; set; }
        /// <summary>本次验证的题型（slider/icons/text），用于失败记录</summary>
        public string? challengeType { get; set; }

        public static HumanVerificationResult Ok(HumanVerificationStatus status)
            => new() { success = true, status = status };
        public static HumanVerificationResult Ok(CaptchaChallenge challenge)
            => new() { success = true, challenge = challenge };
        public static HumanVerificationResult Fail(string errmsg, HumanVerificationStatus? status = null)
            => new() { success = false, errmsg = errmsg, status = status };
    }

    /// <summary>
    /// 按访问 IP 记录人机验证状态。每个 IP 首次访问即要求验证，验证通过后 20 分钟内不再弹出。
    /// 挑战题和答案只保存在服务端内存中，挑战有效期 2 分钟。
    /// </summary>
    public class HumanVerificationService
    {
        public const int IntervalMinutes = 20;
        private const int ChallengeLifetimeSeconds = 120;
        private const int SliderTolerance = 4;
        private const int MaxFailuresBeforeBlock = 6;
        private static readonly TimeSpan BlockDuration = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(5);

        // 验证情况（业务操作）键名
        public const string OpLogin = "login";
        public const string OpRegister = "register";
        public const string OpResetPassword = "resetPassword";
        public const string OpSendCode = "sendCode";
        public const string OpHighRisk = "highRisk";
        public const string OpViewWiki = "viewWiki";
        public const string OpEditWiki = "editWiki";
        public const string OpApplyJoinGroup = "applyJoinGroup";
        public const string OpApplyPromote = "applyPromote";

        private readonly object _lock = new();
        private readonly Dictionary<string, IpState> _states = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ChallengeRecord> _challenges = new(StringComparer.Ordinal);
        private readonly Dictionary<string, TicketRecord> _tickets = new(StringComparer.Ordinal);

        private sealed class IpState
        {
            public DateTime? LastVerifiedUtc { get; set; }
            public int FailCount { get; set; }
            public DateTime? BlockedUntilUtc { get; set; }
        }

        private sealed class TicketRecord
        {
            public required string Ip { get; init; }
            public required DateTime ExpiresUtc { get; init; }
        }

        private sealed class ChallengeRecord
        {
            public required string Ip { get; init; }
            public required string Type { get; init; }
            public required DateTime ExpiresUtc { get; init; }
            public string? Answer { get; init; }
            public int SliderTarget { get; init; }
            public HashSet<int>? TargetIconIds { get; init; }
        }

        public HumanVerificationStatus GetStatus(string ip)
        {
            if (!HumanVerificationSettingService.IsEnabled())
                return new HumanVerificationStatus { required = false, remainingSeconds = 0, enabled = false };

            lock (_lock)
            {
                var now = DateTime.UtcNow;
                var state = GetState(ip);
                if (state.BlockedUntilUtc is { } blockedUntil && blockedUntil > now)
                    return new HumanVerificationStatus
                    {
                        required = true,
                        remainingSeconds = (int)Math.Ceiling((blockedUntil - now).TotalSeconds),
                        enabled = true
                    };

                if (state.LastVerifiedUtc is null)
                    return new HumanVerificationStatus { required = true, remainingSeconds = 0, enabled = true };

                var nextAt = state.LastVerifiedUtc.Value.AddMinutes(IntervalMinutes);
                var remaining = (int)Math.Ceiling((nextAt - now).TotalSeconds);
                return new HumanVerificationStatus
                {
                    required = remaining <= 0,
                    remainingSeconds = Math.Max(0, remaining),
                    enabled = true
                };
            }
        }

        public HumanVerificationResult IssueChallenge(string ip)
        {
            if (!HumanVerificationSettingService.IsEnabled())
                return HumanVerificationResult.Fail("人机验证已关闭",
                    new HumanVerificationStatus { required = false, remainingSeconds = 0, enabled = false });

            lock (_lock)
            {
                var now = DateTime.UtcNow;
                var state = GetState(ip);
                if (state.BlockedUntilUtc is { } blockedUntil && blockedUntil > now)
                {
                    var seconds = (int)Math.Ceiling((blockedUntil - now).TotalSeconds);
                    return HumanVerificationResult.Fail(
                        $"验证失败次数过多，请 {Math.Max(1, seconds / 60 + 1)} 分钟后再试",
                        new HumanVerificationStatus { required = true, remainingSeconds = seconds });
                }

                RemoveExpiredChallenges(now);
                // 重新出题时，作废该 IP 尚未完成的旧题
                foreach (var key in _challenges.Where(x => x.Value.Ip == ip).Select(x => x.Key).ToList())
                    _challenges.Remove(key);

                var allowedTypes = AllowedChallengeTypes();
                var type = allowedTypes[RandomNumberGenerator.GetInt32(allowedTypes.Count)];
                var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(18)).ToLowerInvariant();
                ChallengeRecord record;
                CaptchaChallenge challenge;

                if (type == "slider")
                {
                    var target = RandomNumberGenerator.GetInt32(22, 78);
                    var accent = PickAccent();
                    var svg = BuildSliderSvg(target, accent);
                    record = new ChallengeRecord
                    {
                        Ip = ip,
                        Type = type,
                        ExpiresUtc = now.AddSeconds(ChallengeLifetimeSeconds),
                        SliderTarget = target
                    };
                    challenge = new CaptchaChallenge
                    {
                        type = type,
                        token = token,
                        instruction = "拖动滑块，将拼块移到缺口位置",
                        image = SvgToDataUri(svg),
                        width = CaptchaDrawing.Width,
                        height = CaptchaDrawing.Height
                    };
                }
                else if (type == "icons")
                {
                    var icons = CaptchaDrawing.BuildIcons(out var symbol, out var targets);
                    record = new ChallengeRecord
                    {
                        Ip = ip,
                        Type = type,
                        ExpiresUtc = now.AddSeconds(ChallengeLifetimeSeconds),
                        TargetIconIds = targets
                    };
                    challenge = new CaptchaChallenge
                    {
                        type = type,
                        token = token,
                        instruction = $"请点击图中所有的「{symbol}」图标（共 {targets.Count} 个）",
                        count = targets.Count,
                        icons = icons
                    };
                }
                else
                {
                    var answer = CaptchaDrawing.BuildTextAnswer();
                    var svg = CaptchaDrawing.BuildTextSvg(answer);
                    record = new ChallengeRecord
                    {
                        Ip = ip,
                        Type = type,
                        ExpiresUtc = now.AddSeconds(ChallengeLifetimeSeconds),
                        Answer = answer
                    };
                    challenge = new CaptchaChallenge
                    {
                        type = type,
                        token = token,
                        instruction = "输入图片中的字符，不区分大小写",
                        image = SvgToDataUri(svg),
                        width = CaptchaDrawing.Width,
                        height = CaptchaDrawing.TextHeight,
                        length = answer.Length
                    };
                }

                _challenges[token] = record;
                return HumanVerificationResult.Ok(challenge);
            }
        }

        public HumanVerificationResult Verify(string ip, string? token, string? answer, string? selected)
        {
            if (!HumanVerificationSettingService.IsEnabled())
                return HumanVerificationResult.Fail("人机验证已关闭",
                    new HumanVerificationStatus { required = false, remainingSeconds = 0, enabled = false });

            lock (_lock)
            {
                var now = DateTime.UtcNow;
                var state = GetState(ip);
                if (state.BlockedUntilUtc is { } blockedUntil && blockedUntil > now)
                    return HumanVerificationResult.Fail("验证失败次数过多，请稍后再试", new HumanVerificationStatus { required = true, remainingSeconds = 0 });

                ChallengeRecord? record = null;
                var hasChallenge = !string.IsNullOrWhiteSpace(token) && _challenges.TryGetValue(token, out record);
                if (!hasChallenge || record!.Ip != ip || record.ExpiresUtc <= now)
                {
                    if (hasChallenge)
                        _challenges.Remove(token!);
                    var invalidResult = HumanVerificationResult.Fail("验证题目已失效，请重新验证",
                        new HumanVerificationStatus { required = true, remainingSeconds = 0 });
                    if (hasChallenge)
                        invalidResult.challengeType = record!.Type;
                    return invalidResult;
                }

                var passed = record.Type switch
                {
                    "slider" => int.TryParse(answer, out var position)
                        && position is >= 0 and <= 100
                        && Math.Abs(position - record.SliderTarget) <= SliderTolerance,
                    "icons" => CheckIcons(record.TargetIconIds, selected),
                    "text" => !string.IsNullOrWhiteSpace(record.Answer)
                        && string.Equals(record.Answer, (answer ?? "").Trim(), StringComparison.OrdinalIgnoreCase),
                    _ => false
                };

                _challenges.Remove(token!);
                if (!passed)
                {
                    state.FailCount++;
                    if (state.FailCount >= MaxFailuresBeforeBlock)
                    {
                        state.BlockedUntilUtc = now.Add(BlockDuration);
                        state.FailCount = 0;
                        var blockedResult = HumanVerificationResult.Fail("验证失败次数过多，请 2 分钟后再试",
                            new HumanVerificationStatus { required = true, remainingSeconds = 0 });
                        blockedResult.challengeType = record.Type;
                        return blockedResult;
                    }
                    var failedResult = HumanVerificationResult.Fail("验证未通过，请重试", new HumanVerificationStatus { required = true, remainingSeconds = 0 });
                    failedResult.challengeType = record.Type;
                    return failedResult;
                }

                state.LastVerifiedUtc = now;
                state.FailCount = 0;
                state.BlockedUntilUtc = null;
                // 同一 IP 的其他未完成题目一并作废
                foreach (var key in _challenges.Where(x => x.Value.Ip == ip).Select(x => x.Key).ToList())
                    _challenges.Remove(key);

                RemoveExpiredTickets(now);
                var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
                _tickets[ticket] = new TicketRecord
                {
                    Ip = ip,
                    ExpiresUtc = now.Add(TicketLifetime)
                };

                var result = HumanVerificationResult.Ok(new HumanVerificationStatus
                {
                    required = false,
                    remainingSeconds = IntervalMinutes * 60
                });
                result.ticket = ticket;
                return result;
            }
        }

        /// <summary>
        /// 验证成功后的一次性票据，5 分钟内有效，同一张票据只能用于一次敏感操作（登录、注册或发送邮箱验证码）。
        /// </summary>
        public bool ConsumeTicket(string ip, string? ticket, out string? errmsg)
        {
            errmsg = null;
            if (!HumanVerificationSettingService.IsEnabled())
                return true;

            lock (_lock)
            {
                var now = DateTime.UtcNow;
                RemoveExpiredTickets(now);
                if (string.IsNullOrWhiteSpace(ticket)
                    || !_tickets.TryGetValue(ticket, out var record)
                    || record.Ip != ip
                    || record.ExpiresUtc <= now)
                {
                    errmsg = "请先完成安全验证";
                    return false;
                }
                _tickets.Remove(ticket);
                return true;
            }
        }

        /// <summary>判断某业务操作对当前身份是否需要先完成人机验证。</summary>
        public bool IsOperationRequired(string operation, int userId, int userType)
        {
            var setting = HumanVerificationSettingService.Read();
            if (!setting.Enabled) return false;
            if (!OperationSelected(setting.Operations, operation)) return false;
            return IdentitySelected(setting.Identities, userId, userType);
        }

        private static bool OperationSelected(HumanVerificationSettingService.OperationFlags ops, string op) => op switch
        {
            OpLogin => ops.Login,
            OpRegister => ops.Register,
            OpResetPassword => ops.ResetPassword,
            OpSendCode => ops.SendCode,
            OpHighRisk => ops.HighRisk,
            OpViewWiki => ops.ViewWiki,
            OpEditWiki => ops.EditWiki,
            OpApplyJoinGroup => ops.ApplyJoinGroup,
            OpApplyPromote => ops.ApplyPromote,
            _ => false
        };

        private static bool IdentitySelected(HumanVerificationSettingService.IdentityFlags ident, int userId, int userType)
        {
            if (userId <= 0) return ident.Anonymous;
            return userType switch
            {
                >= 9 => ident.SuperAdmin, // 超管/站长
                8 => ident.Admin,
                1 => ident.Member,
                _ => ident.Guest         // 游客
            };
        }

        /// <summary>当前允许出的挑战类型（slider/icons/text），未勾选时回退滑块。</summary>
        public List<string> AllowedChallengeTypes()
        {
            var types = new List<string>();
            var t = HumanVerificationSettingService.Read().Types;
            if (t.Slider) types.Add("slider");
            if (t.Icons) types.Add("icons");
            if (t.Char) types.Add("text");
            if (types.Count == 0) types.Add("slider");
            return types;
        }

        /// <summary>当前身份适用的验证间隔（分钟），单独配置优先，否则全局默认。</summary>
        public int IntervalMinutesFor(int userId, int userType)
        {
            var setting = HumanVerificationSettingService.Read();
            var ov = setting.Overrides.FirstOrDefault(o =>
                o.TargetKind == "user" ? o.TargetId == userId : o.TargetId == userType);
            return ov?.IntervalMinutes is { } m ? Math.Clamp(m, 10, 75) : IntervalMinutes;
        }

        private void RemoveExpiredTickets(DateTime now)
        {
            foreach (var key in _tickets.Where(x => x.Value.ExpiresUtc <= now).Select(x => x.Key).ToList())
                _tickets.Remove(key);
        }

        public static string ResolveClientIp(HttpContext context)
        {
            var remote = NormalizeAddress(context.Connection.RemoteIpAddress);
            // 仅当直连方是本机/内网反向代理时，才信任转发头，避免公网客户端伪造 IP
            if (remote is not null && !IsPrivateOrLoopback(remote))
                return remote.ToString();

            var forwarded = TryParseAddress(context.Request.Headers["X-Forwarded-For"].FirstOrDefault());
            if (forwarded is not null)
                return forwarded.ToString();
            var realIp = TryParseAddress(context.Request.Headers["X-Real-IP"].FirstOrDefault());
            if (realIp is not null)
                return realIp.ToString();
            return remote?.ToString() ?? "unknown";
        }

        private static IPAddress? NormalizeAddress(IPAddress? address)
        {
            if (address is not null && address.IsIPv4MappedToIPv6)
                return address.MapToIPv4();
            return address;
        }

        private static IPAddress? TryParseAddress(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            text = text.Trim().Trim('"');
            var comma = text.IndexOf(',');
            if (comma >= 0)
                text = text[..comma].Trim();
            if (text.Length == 0 || text.Equals("unknown", StringComparison.OrdinalIgnoreCase))
                return null;

            if (IPAddress.TryParse(text, out var direct))
                return NormalizeAddress(direct);

            if (text.StartsWith('['))
            {
                var end = text.IndexOf(']');
                if (end > 0 && IPAddress.TryParse(text[1..end], out var v6))
                    return NormalizeAddress(v6);
            }

            var colon = text.LastIndexOf(':');
            if (colon > 0 && text.IndexOf(':') == colon
                && IPAddress.TryParse(text[..colon], out var v4))
                return NormalizeAddress(v4);
            return null;
        }

        private static bool IsPrivateOrLoopback(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();
            if (IPAddress.IsLoopback(address))
                return true;
            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                var bytes = address.GetAddressBytes();
                return bytes[0] == 10
                    || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                    || (bytes[0] == 192 && bytes[1] == 168)
                    || (bytes[0] == 169 && bytes[1] == 254)
                    || (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127);
            }
            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal)
                    return true;
                var text = address.ToString();
                return text.StartsWith("fc", StringComparison.OrdinalIgnoreCase)
                    || text.StartsWith("fd", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private IpState GetState(string ip)
        {
            if (!_states.TryGetValue(ip, out var state))
            {
                state = new IpState();
                _states[ip] = state;
            }
            return state;
        }

        private static bool CheckIcons(HashSet<int>? expected, string? selected)
        {
            if (expected is null || string.IsNullOrWhiteSpace(selected))
                return false;
            var ids = selected.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => int.TryParse(x, out var id) ? id : -1)
                .Where(x => x >= 0)
                .Distinct()
                .ToList();
            return ids.Count == expected.Count && ids.All(expected.Contains);
        }

        private void RemoveExpiredChallenges(DateTime now)
        {
            foreach (var key in _challenges.Where(x => x.Value.ExpiresUtc <= now).Select(x => x.Key).ToList())
                _challenges.Remove(key);
        }

        private static string PickAccent()
        {
            string[] colors = ["#38bdf8", "#a78bfa", "#34d399", "#fbbf24", "#fb7185"];
            return colors[RandomNumberGenerator.GetInt32(colors.Length)];
        }

        private static string SvgToDataUri(string svg)
        {
            return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        }

        private static string BuildSliderSvg(int targetPercent, string accent)
        {
            const int w = CaptchaDrawing.Width;
            const int h = CaptchaDrawing.Height;
            const int piece = CaptchaDrawing.PieceSize;
            var holeX = targetPercent * (w - piece) / 100;
            var holeY = (h - piece) / 2;
            var random = new Random(RandomNumberGenerator.GetInt32(int.MaxValue));
            var sb = new StringBuilder();
            sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{w}' height='{h}' viewBox='0 0 {w} {h}'>");
            sb.Append("<defs><linearGradient id='bg' x1='0' y1='0' x2='1' y2='1'>");
            sb.Append("<stop offset='0' stop-color='#0f172a'/><stop offset='0.5' stop-color='#1e1b4b'/><stop offset='1' stop-color='#312e81'/></linearGradient>");
            sb.Append("<linearGradient id='piece' x1='0' y1='0' x2='1' y2='1'>");
            sb.Append($"<stop offset='0' stop-color='{accent}'/><stop offset='1' stop-color='#c084fc'/></linearGradient></defs>");
            sb.Append($"<rect width='{w}' height='{h}' fill='url(#bg)'/>");
            for (var i = 0; i < 18; i++)
            {
                var x1 = random.Next(0, w);
                var y1 = random.Next(0, h);
                var x2 = random.Next(0, w);
                var y2 = random.Next(0, h);
                sb.Append($"<line x1='{x1}' y1='{y1}' x2='{x2}' y2='{y2}' stroke='#818cf8' stroke-opacity='{random.Next(4, 14) / 100.0}' stroke-width='{random.Next(1, 4)}'/>");
            }
            for (var i = 0; i < 12; i++)
            {
                sb.Append($"<circle cx='{random.Next(0, w)}' cy='{random.Next(0, h)}' r='{random.Next(2, 10)}' fill='{accent}' fill-opacity='{random.Next(4, 12) / 100.0}'/>");
            }
            sb.Append($"<rect x='{holeX}' y='{holeY}' width='{piece}' height='{piece}' rx='10' fill='#020617' fill-opacity='0.92' stroke='#e2e8f0' stroke-opacity='0.85' stroke-width='2' stroke-dasharray='6 4'/>");
            sb.Append($"<rect x='{holeX + 4}' y='{holeY + 4}' width='{piece - 8}' height='{piece - 8}' rx='7' fill='url(#piece)' fill-opacity='0.10'/>");
            sb.Append("<text x='12' y='22' fill='#a5b4fc' font-size='11' font-family='Arial,sans-serif'>海岏安全验证</text>");
            sb.Append("</svg>");
            return sb.ToString();
        }
    }

    internal static class CaptchaDrawing
    {
        public const int Width = 320;
        public const int Height = 140;
        public const int TextHeight = 120;
        public const int PieceSize = 52;
        private static readonly string[] Symbols = ["★", "♥", "♣", "♠", "●", "▲", "■", "◆"];
        private static readonly string[] IconColors = ["#67e8f9", "#c4b5fd", "#6ee7b7", "#fcd34d", "#fda4af", "#93c5fd"];
        private const string TextChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static List<CaptchaIcon> BuildIcons(out string targetSymbol, out HashSet<int> targetIds)
        {
            var random = new Random(RandomNumberGenerator.GetInt32(int.MaxValue));
            targetSymbol = Symbols[RandomNumberGenerator.GetInt32(Symbols.Length)];
            var targetIndexes = Enumerable.Range(0, 12)
                .OrderBy(_ => random.Next())
                .Take(3)
                .ToHashSet();
            targetIds = targetIndexes;

            var result = new List<CaptchaIcon>(12);
            for (var i = 0; i < 12; i++)
            {
                var symbol = targetIndexes.Contains(i) ? targetSymbol : PickDecoySymbol(targetSymbol);
                var col = i % 4;
                var row = i / 4;
                result.Add(new CaptchaIcon
                {
                    id = i,
                    symbol = symbol,
                    color = IconColors[Math.Max(0, Array.IndexOf(Symbols, symbol)) % IconColors.Length],
                    x = 13 + col * 24 + random.Next(-2, 3),
                    y = 16 + row * 31 + random.Next(-3, 4)
                });
            }
            return result;
        }

        private static string PickDecoySymbol(string target)
        {
            while (true)
            {
                var symbol = Symbols[RandomNumberGenerator.GetInt32(Symbols.Length)];
                if (symbol != target)
                    return symbol;
            }
        }

        public static string BuildTextAnswer()
        {
            var chars = new char[5];
            for (var i = 0; i < chars.Length; i++)
                chars[i] = TextChars[RandomNumberGenerator.GetInt32(TextChars.Length)];
            return new string(chars);
        }

        public static string BuildTextSvg(string answer)
        {
            const int w = Width;
            const int h = TextHeight;
            var random = new Random(RandomNumberGenerator.GetInt32(int.MaxValue));
            var sb = new StringBuilder();
            sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{w}' height='{h}' viewBox='0 0 {w} {h}'>");
            sb.Append("<defs><linearGradient id='paper' x1='0' y1='0' x2='1' y2='1'>");
            sb.Append("<stop offset='0' stop-color='#f8fafc'/><stop offset='1' stop-color='#e0e7ff'/></linearGradient></defs>");
            sb.Append($"<rect width='{w}' height='{h}' fill='url(#paper)'/>");
            for (var i = 0; i < 10; i++)
            {
                var y = random.Next(8, h - 8);
                sb.Append($"<path d='M0 {y} Q{w / 4} {random.Next(0, h)} {w / 2} {y} T{w} {random.Next(8, h - 8)}' fill='none' stroke='#6366f1' stroke-opacity='{random.Next(4, 10) / 100.0}' stroke-width='1'/>");
            }
            for (var i = 0; i < 36; i++)
            {
                sb.Append($"<circle cx='{random.Next(0, w)}' cy='{random.Next(0, h)}' r='{random.Next(1, 3)}' fill='#312e81' fill-opacity='{random.Next(6, 18) / 100.0}'/>");
            }
            for (var i = 0; i < answer.Length; i++)
            {
                var x = 36 + i * 56 + random.Next(-4, 5);
                var y = 83 + random.Next(-6, 7);
                var angle = random.Next(-20, 21);
                var color = random.Next(3) switch
                {
                    0 => "#172554",
                    1 => "#312e81",
                    _ => "#1e293b"
                };
                sb.Append($"<text x='{x}' y='{y}' fill='{color}' font-size='{44 + random.Next(-4, 5)}' font-family='DejaVu Sans,Arial,sans-serif' font-weight='700' transform='rotate({angle} {x} {y})'>{answer[i]}</text>");
            }
            sb.Append("</svg>");
            return sb.ToString();
        }
    }
}
