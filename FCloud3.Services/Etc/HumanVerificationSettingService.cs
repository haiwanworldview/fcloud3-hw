using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 人机验证配置：保存在 Data/HumanVerification/settings.json。
    /// 除全量开关外，还可按弹出身份、验证类型、验证情况分别勾选；
    /// 支持命名预设，以及按用户 / 用户等级的单独配置（挑战类型、验证间隔）。
    /// 默认预设即出厂勾选态，与管理面板样板一致。
    /// </summary>
    public static class HumanVerificationSettingService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static Setting? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "HumanVerification", "settings.json");

        /// <summary>弹出身份：超管/站长、管理、会员、游客、未登录</summary>
        public class IdentityFlags
        {
            public bool SuperAdmin { get; set; } = false;
            public bool Admin { get; set; } = false;
            public bool Member { get; set; } = false;
            public bool Guest { get; set; } = true;
            public bool Anonymous { get; set; } = true;
        }

        /// <summary>验证类型：滑块、图形(图标点选)、字符</summary>
        public class TypeFlags
        {
            public bool Slider { get; set; } = true;
            public bool Icons { get; set; } = false;
            public bool Char { get; set; } = false;
        }

        /// <summary>验证情况：各业务操作</summary>
        public class OperationFlags
        {
            public bool Login { get; set; } = true;
            public bool Register { get; set; } = true;
            public bool ResetPassword { get; set; } = true;
            public bool SendCode { get; set; } = true;
            public bool HighRisk { get; set; } = true;
            public bool ViewWiki { get; set; } = false;
            public bool EditWiki { get; set; } = false;
            public bool ApplyJoinGroup { get; set; } = false;
            public bool ApplyPromote { get; set; } = false;
        }

        public class Preset
        {
            public string Name { get; set; } = "";
            public IdentityFlags Identities { get; set; } = new();
            public TypeFlags Types { get; set; } = new();
            public OperationFlags Operations { get; set; } = new();
        }

        /// <summary>单独配置：按用户(TargetKind=user) 或按用户等级(TargetKind=level)</summary>
        public class Override
        {
            public string TargetKind { get; set; } = "level";
            public int TargetId { get; set; }
            public TypeFlags Types { get; set; } = new();
            public int IntervalMinutes { get; set; } = 20;
        }

        public class Setting
        {
            public bool Enabled { get; set; } = true;
            public IdentityFlags Identities { get; set; } = new();
            public TypeFlags Types { get; set; } = new();
            public OperationFlags Operations { get; set; } = new();
            public List<Preset> Presets { get; set; } = new();
            public List<Override> Overrides { get; set; } = new();
            public string Updated { get; set; } = "";
            public int UpdatedBy { get; set; }
            public string UpdatedByName { get; set; } = "";
        }

        /// <summary>出厂默认预设（样板勾选态）。</summary>
        public static Setting DefaultSetting() => new()
        {
            Enabled = true,
            Identities = new IdentityFlags { SuperAdmin = false, Admin = false, Member = false, Guest = true, Anonymous = true },
            Types = new TypeFlags { Slider = true, Icons = false, Char = false },
            Operations = new OperationFlags { Login = true, Register = true, ResetPassword = true, SendCode = true, HighRisk = true, ViewWiki = false, EditWiki = false, ApplyJoinGroup = false, ApplyPromote = false },
            Presets = new List<Preset>(),
            Overrides = new List<Override>()
        };

        public static void ResetCache()
        {
            lock (FileLock)
            {
                _cache = null;
            }
        }

        // ---- 勾选项中文标签，供整合日志完整记录 ----
        private static readonly (string Key, string Label)[] IdentityLabels =
        {
            ("SuperAdmin", "超管/站长"), ("Admin", "管理"), ("Member", "会员"), ("Guest", "游客"), ("Anonymous", "未登录")
        };
        private static readonly (string Key, string Label)[] TypeLabels =
        {
            ("Slider", "滑块"), ("Icons", "图形"), ("Char", "字符")
        };
        private static readonly (string Key, string Label)[] OperationLabels =
        {
            ("Login", "登录"), ("Register", "注册"), ("ResetPassword", "找回密码"), ("SendCode", "发送验证码"),
            ("HighRisk", "执行高危操作"), ("ViewWiki", "查看词条"), ("EditWiki", "编辑词条"),
            ("ApplyJoinGroup", "申请加入组"), ("ApplyPromote", "申请转正")
        };

        private static string SelectedIdentity(IdentityFlags f) => string.Join("、", IdentityLabels.Where(x => x.Key switch
        {
            "SuperAdmin" => f.SuperAdmin, "Admin" => f.Admin, "Member" => f.Member, "Guest" => f.Guest, _ => f.Anonymous
        }).Select(x => x.Label));

        private static string SelectedType(TypeFlags f) => string.Join("、", TypeLabels.Where(x => x.Key switch
        {
            "Slider" => f.Slider, "Icons" => f.Icons, _ => f.Char
        }).Select(x => x.Label));

        private static string SelectedOperation(OperationFlags f) => string.Join("、", OperationLabels.Where(x => x.Key switch
        {
            "Login" => f.Login, "Register" => f.Register, "ResetPassword" => f.ResetPassword, "SendCode" => f.SendCode,
            "HighRisk" => f.HighRisk, "ViewWiki" => f.ViewWiki, "EditWiki" => f.EditWiki,
            "ApplyJoinGroup" => f.ApplyJoinGroup, _ => f.ApplyPromote
        }).Select(x => x.Label));

        /// <summary>把完整配置勾选状态汇总成可读文本，写入整合日志。</summary>
        public static string Describe(Setting s)
        {
            var parts = new List<string>
            {
                $"启用={(s.Enabled ? "是" : "否")}",
                $"身份：{(string.IsNullOrEmpty(SelectedIdentity(s.Identities)) ? "无" : SelectedIdentity(s.Identities))}",
                $"类型：{(string.IsNullOrEmpty(SelectedType(s.Types)) ? "无" : SelectedType(s.Types))}",
                $"情况：{(string.IsNullOrEmpty(SelectedOperation(s.Operations)) ? "无" : SelectedOperation(s.Operations))}",
                $"保存预设：{s.Presets.Count} 个",
                $"单独配置：{s.Overrides.Count} 条"
            };
            return string.Join("；", parts);
        }

        public static string DescribePreset(Preset p)
        {
            return $"预设「{p.Name}」：身份：{(string.IsNullOrEmpty(SelectedIdentity(p.Identities)) ? "无" : SelectedIdentity(p.Identities))}"
                + $"；类型：{(string.IsNullOrEmpty(SelectedType(p.Types)) ? "无" : SelectedType(p.Types))}"
                + $"；情况：{(string.IsNullOrEmpty(SelectedOperation(p.Operations)) ? "无" : SelectedOperation(p.Operations))}";
        }

        public static string DescribeOverride(Override o)
        {
            var target = o.TargetKind == "user" ? $"用户ID:{o.TargetId}" : $"用户等级:{o.TargetId}";
            return $"{target}；类型：{(string.IsNullOrEmpty(SelectedType(o.Types)) ? "无" : SelectedType(o.Types))}；间隔 {o.IntervalMinutes} 分钟";
        }

        private static Setting ReadUnlocked()
        {
            if (_cache is not null)
                return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var text = File.ReadAllText(FilePath);
                    var parsed = JsonSerializer.Deserialize<Setting>(text);
                    _cache = Normalize(parsed ?? DefaultSetting());
                }
                else
                {
                    _cache = DefaultSetting();
                }
            }
            catch
            {
                _cache = DefaultSetting();
            }
            return _cache;
        }

        /// <summary>补齐旧版 JSON 缺失的子对象，避免空引用。</summary>
        private static Setting Normalize(Setting s)
        {
            s.Identities ??= new IdentityFlags();
            s.Types ??= new TypeFlags();
            s.Operations ??= new OperationFlags();
            s.Presets ??= new List<Preset>();
            s.Overrides ??= new List<Override>();
            foreach (var p in s.Presets)
            {
                p.Identities ??= new IdentityFlags();
                p.Types ??= new TypeFlags();
                p.Operations ??= new OperationFlags();
            }
            foreach (var o in s.Overrides)
            {
                o.Types ??= new TypeFlags();
                o.IntervalMinutes = Math.Clamp(o.IntervalMinutes, 10, 75);
            }
            return s;
        }

        public static Setting Read()
        {
            lock (FileLock)
            {
                var s = ReadUnlocked();
                return Clone(s);
            }
        }

        public static bool IsEnabled()
        {
            lock (FileLock)
            {
                return ReadUnlocked().Enabled;
            }
        }

        public static bool SetEnabled(bool enabled, int operatorId, string? operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var old = ReadUnlocked();
                var data = Clone(old);
                data.Enabled = enabled;
                data.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                data.UpdatedBy = operatorId;
                data.UpdatedByName = (operatorName ?? "").Trim();
                return Commit(data, out errmsg);
            }
        }

        /// <summary>整体保存当前配置（保存当前设置并使用）。</summary>
        public static bool Save(Setting data, int operatorId, string? operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var clone = Normalize(Clone(data));
                clone.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                clone.UpdatedBy = operatorId;
                clone.UpdatedByName = (operatorName ?? "").Trim();
                return Commit(clone, out errmsg);
            }
        }

        /// <summary>套用出厂默认预设（保留全量开关状态与已存预设、单独配置）。</summary>
        public static bool UseDefaultPreset(int operatorId, string? operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var old = ReadUnlocked();
                var data = Clone(old);
                var def = DefaultSetting();
                data.Identities = def.Identities;
                data.Types = def.Types;
                data.Operations = def.Operations;
                data.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                data.UpdatedBy = operatorId;
                data.UpdatedByName = (operatorName ?? "").Trim();
                return Commit(data, out errmsg);
            }
        }

        /// <summary>把当前勾选状态保存为命名预设（重名则覆盖）。</summary>
        public static bool SavePreset(string name, IdentityFlags identities, TypeFlags types, OperationFlags operations,
            int operatorId, string? operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var old = ReadUnlocked();
                var data = Clone(old);
                name = (name ?? "").Trim();
                if (name.Length == 0)
                {
                    errmsg = "预设名称不能为空";
                    return false;
                }
                var preset = new Preset
                {
                    Name = name,
                    Identities = Clone(identities),
                    Types = Clone(types),
                    Operations = Clone(operations)
                };
                var idx = data.Presets.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                    data.Presets[idx] = preset;
                else
                    data.Presets.Add(preset);
                data.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                data.UpdatedBy = operatorId;
                data.UpdatedByName = (operatorName ?? "").Trim();
                return Commit(data, out errmsg);
            }
        }

        /// <summary>套用指定命名预设。</summary>
        public static bool UsePreset(string name, int operatorId, string? operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var old = ReadUnlocked();
                var data = Clone(old);
                var preset = data.Presets.FirstOrDefault(p => string.Equals(p.Name, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                if (preset is null)
                {
                    errmsg = "找不到该预设";
                    return false;
                }
                data.Identities = Clone(preset.Identities);
                data.Types = Clone(preset.Types);
                data.Operations = Clone(preset.Operations);
                data.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                data.UpdatedBy = operatorId;
                data.UpdatedByName = (operatorName ?? "").Trim();
                return Commit(data, out errmsg);
            }
        }

        /// <summary>写入或更新一条单独配置（按用户 / 等级，同名目标唯一）。</summary>
        public static bool SaveOverride(Override ov, int operatorId, string? operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var old = ReadUnlocked();
                var data = Clone(old);
                ov ??= new Override();
                ov.TargetKind = ov.TargetKind == "user" ? "user" : "level";
                ov.IntervalMinutes = Math.Clamp(ov.IntervalMinutes, 10, 75);
                ov.Types ??= new TypeFlags();
                var idx = data.Overrides.FindIndex(o => o.TargetKind == ov.TargetKind && o.TargetId == ov.TargetId);
                if (idx >= 0)
                    data.Overrides[idx] = ov;
                else
                    data.Overrides.Add(ov);
                data.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                data.UpdatedBy = operatorId;
                data.UpdatedByName = (operatorName ?? "").Trim();
                return Commit(data, out errmsg);
            }
        }

        private static bool Commit(Setting data, out string? errmsg)
        {
            try
            {
                var dir = Path.GetDirectoryName(FilePath);
                if (dir is not null)
                    Directory.CreateDirectory(dir);
                var tempPath = FilePath + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(data));
                File.Move(tempPath, FilePath, true);
            }
            catch
            {
                errmsg = "保存人机验证设置失败";
                return false;
            }
            _cache = data;
            errmsg = null;
            return true;
        }

        private static Setting Clone(Setting s) => new()
        {
            Enabled = s.Enabled,
            Identities = Clone(s.Identities),
            Types = Clone(s.Types),
            Operations = Clone(s.Operations),
            Presets = s.Presets.Select(Clone).ToList(),
            Overrides = s.Overrides.Select(Clone).ToList(),
            Updated = s.Updated,
            UpdatedBy = s.UpdatedBy,
            UpdatedByName = s.UpdatedByName
        };

        private static Preset Clone(Preset p) => new()
        {
            Name = p.Name,
            Identities = Clone(p.Identities),
            Types = Clone(p.Types),
            Operations = Clone(p.Operations)
        };

        private static Override Clone(Override o) => new()
        {
            TargetKind = o.TargetKind,
            TargetId = o.TargetId,
            Types = Clone(o.Types),
            IntervalMinutes = o.IntervalMinutes
        };

        private static IdentityFlags Clone(IdentityFlags f) => new()
        {
            SuperAdmin = f.SuperAdmin, Admin = f.Admin, Member = f.Member, Guest = f.Guest, Anonymous = f.Anonymous
        };

        private static TypeFlags Clone(TypeFlags f) => new()
        {
            Slider = f.Slider, Icons = f.Icons, Char = f.Char
        };

        private static OperationFlags Clone(OperationFlags f) => new()
        {
            Login = f.Login, Register = f.Register, ResetPassword = f.ResetPassword, SendCode = f.SendCode,
            HighRisk = f.HighRisk, ViewWiki = f.ViewWiki, EditWiki = f.EditWiki,
            ApplyJoinGroup = f.ApplyJoinGroup, ApplyPromote = f.ApplyPromote
        };
    }
}
