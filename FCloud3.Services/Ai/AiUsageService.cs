using FCloud3.Entities.Ai;
using FCloud3.Repos.Ai;
using FCloud3.Repos.Identities;

namespace FCloud3.Services.Ai
{
    public class AiUsageService(
        AiUsageRecordRepo repo,
        AiInstanceConfigRepo configRepo,
        AiConversationRepo conversationRepo,
        AiMessageRepo messageRepo,
        UserRepo userRepo)
    {
        /// <summary>查询某用户在某AI实例的累计用量</summary>
        public int GetUserConfigUsage(int userId, int aiInstanceConfigId, DateTime? since = null)
        {
            since ??= DateTime.Now.Date;
            return repo.Existing
                .Where(x => x.UserId == userId && x.AiInstanceConfigId == aiInstanceConfigId && x.Created >= since)
                .Sum(x => x.TotalTokens);
        }

        /// <summary>查询某AI实例的累计用量（所有成员）</summary>
        public int GetConfigUsage(int aiInstanceConfigId, DateTime? since = null)
        {
            since ??= DateTime.Now.Date;
            return repo.Existing
                .Where(x => x.AiInstanceConfigId == aiInstanceConfigId && x.Created >= since)
                .Sum(x => x.TotalTokens);
        }

        /// <summary>查询某团体的累计用量（通过AI实例配置反查）</summary>
        public int GetGroupUsage(int groupId, DateTime? since = null)
        {
            since ??= DateTime.Now.Date;
            var configIds = configRepo.GetByGroupIdAll(groupId).Select(x => x.Id).ToList();
            if (configIds.Count == 0) return 0;
            return repo.Existing
                .Where(x => configIds.Contains(x.AiInstanceConfigId) && x.Created >= since)
                .Sum(x => x.TotalTokens);
        }

        /// <summary>查询某AI实例的用量排行</summary>
        public List<ConfigUsageSummary> GetConfigUsageRanking(int aiInstanceConfigId, DateTime? since = null)
        {
            since ??= DateTime.Now.Date;
            var query = repo.Existing
                .Where(x => x.AiInstanceConfigId == aiInstanceConfigId && x.Created >= since);

            return FillUserNames(query
                .GroupBy(x => x.UserId)
                .Select(g => new { g.Key, Total = g.Sum(x => x.TotalTokens), Count = g.Count() })
                .ToList()
                .Select(x => new ConfigUsageSummary(x.Key, x.Total, x.Count))
                .OrderByDescending(x => x.TotalTokens)
                .ToList());
        }

        /// <summary>查询某团体的用量排行（通过AI实例配置反查）</summary>
        public List<ConfigUsageSummary> GetGroupUsageRanking(int groupId, DateTime? since = null)
        {
            since ??= DateTime.Now.Date;
            var configIds = configRepo.GetByGroupIdAll(groupId).Select(x => x.Id).ToList();
            if (configIds.Count == 0) return [];

            return FillUserNames(repo.Existing
                .Where(x => configIds.Contains(x.AiInstanceConfigId) && x.Created >= since)
                .GroupBy(x => x.UserId)
                .Select(g => new { g.Key, Total = g.Sum(x => x.TotalTokens), Count = g.Count() })
                .ToList()
                .Select(x => new ConfigUsageSummary(x.Key, x.Total, x.Count))
                .OrderByDescending(x => x.TotalTokens)
                .ToList());
        }

        /// <summary>查询团体用量趋势（按固定桶汇总）：8h=逐小时共8小时（含当前小时），24h=每3小时一桶共8桶（右端对齐ceil(当前小时)），7d=每天一桶共7天，8w=每周一桶共8周（对齐周一）；instanceId=0 表示全部实例</summary>
        public List<UsageTrendBucket> GetGroupUsageTrend(int groupId, string mode, int instanceId = 0)
        {
            List<int> configIds;
            if (instanceId > 0)
                configIds = [instanceId];
            else
                configIds = configRepo.GetByGroupIdAll(groupId).Select(x => x.Id).ToList();
            if (configIds.Count == 0) return [];

            var now = DateTime.Now;
            List<DateTime> starts;
            double bucketHours;
            Func<DateTime, string> label;
            switch (mode)
            {
                case "8h":
                    bucketHours = 1;
                    var floorHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);
                    starts = Enumerable.Range(0, 8).Select(i => floorHour.AddHours(i - 7)).ToList();
                    label = t => t.Hour.ToString();
                    break;
                case "24h":
                    bucketHours = 3;
                    var ceil = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);
                    if (now > ceil) ceil = ceil.AddHours(1);
                    starts = Enumerable.Range(0, 8).Select(i => ceil.AddHours(-24 + i * 3)).ToList();
                    label = t => t.Hour.ToString();
                    break;
                case "7d":
                    bucketHours = 24;
                    var today = now.Date;
                    starts = Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).ToList();
                    label = t => $"{t:MM-dd}";
                    break;
                case "8w":
                    bucketHours = 24 * 7;
                    var diffToMonday = ((int)now.DayOfWeek + 6) % 7;
                    var monday = now.Date.AddDays(-diffToMonday);
                    starts = Enumerable.Range(0, 8).Select(i => monday.AddDays(7 * (i - 7))).ToList();
                    label = t => $"{t:MM-dd}";
                    break;
                default:
                    return [];
            }

            var since = starts[0];
            var records = repo.Existing
                .Where(x => configIds.Contains(x.AiInstanceConfigId) && x.Created >= since)
                .Select(x => new { x.Created, x.TotalTokens })
                .ToList();

            var totals = new int[starts.Count];
            var counts = new int[starts.Count];
            foreach (var r in records)
            {
                int idx = (int)Math.Floor((r.Created - since).TotalHours / bucketHours);
                if (idx < 0 || idx >= starts.Count) continue;
                totals[idx] += r.TotalTokens;
                counts[idx]++;
            }
            Func<DateTime, DateTime, string> rangeLabel = mode switch
            {
                "8w" => (s, e) => $"{s:MM-dd}~{e:MM-dd}",
                "7d" => (s, e) => $"{s:MM-dd} {s:HH:mm}-{e:HH:mm}",
                _ => (s, e) => $"{s:HH:mm}-{e:HH:mm}"
            };
            return starts.Select((s, i) =>
            {
                var end = s.AddHours(bucketHours).AddMinutes(-1);
                return new UsageTrendBucket(label(s), rangeLabel(s, end), totals[i], counts[i]);
            }).ToList();
        }

        /// <summary>团体用量明细（分页，instanceId=0 表示全部实例）</summary>
        public List<AiUsageRecordViewItem> GetGroupRecords(int groupId, int instanceId, int skip, int take = 20)
        {
            List<int> configIds;
            if (instanceId > 0)
                configIds = [instanceId];
            else
                configIds = configRepo.GetByGroupIdAll(groupId).Select(x => x.Id).ToList();
            if (configIds.Count == 0) return [];

            var configs = configRepo.GetByGroupIdAll(groupId).ToDictionary(x => x.Id, x => x.InstanceName);
            var records = repo.TakeRange(skip, take, configIds).ToList();
            if (records.Count == 0) return [];

            var users = userRepo.CachedItemsByIds(records.Select(x => x.UserId).Distinct().ToList());
            return records.Select(r => new AiUsageRecordViewItem
            {
                Id = r.Id,
                UserId = r.UserId,
                AiInstanceConfigId = r.AiInstanceConfigId,
                InputTokens = r.InputTokens,
                OutputTokens = r.OutputTokens,
                TotalTokens = r.TotalTokens,
                ModelName = r.ModelName,
                Success = r.Success,
                PromptSummary = r.PromptSummary,
                RelatedWikiItemId = r.RelatedWikiItemId,
                ConversationId = r.ConversationId,
                DurationMs = r.DurationMs,
                CachedInputTokens = r.CachedInputTokens,
                Created = r.Created,
                UserName = users.FirstOrDefault(u => u.Id == r.UserId)?.Name ?? "??",
                InstanceName = configs.GetValueOrDefault(r.AiInstanceConfigId) ?? "??"
            }).ToList();
        }

        /// <summary>团体管理员审计用：查看指定对话的消息列表（校验对话属于该团体）</summary>
        public List<AiChatMessageViewModel>? GetGroupConversationMessages(int groupId, int conversationId, out string? errmsg)
        {
            if (CheckConversationInGroup(groupId, conversationId, out errmsg) is null)
                return null;
            return messageRepo.GetByConversationId(conversationId)
                .Select(AiChatMessageViewModel.FromEntity)
                .ToList();
        }

        /// <summary>团体管理员审计用：获取指定对话所属的AI实例信息（校验对话属于该团体）</summary>
        public AiConversationInstanceInfo? GetGroupConversationInstanceInfo(int groupId, int conversationId, out string? errmsg)
        {
            var config = CheckConversationInGroup(groupId, conversationId, out errmsg);
            if (config is null)
                return null;
            return new AiConversationInstanceInfo(config.Id, config.InstanceName);
        }

        private AiInstanceConfig? CheckConversationInGroup(int groupId, int conversationId, out string? errmsg)
        {
            errmsg = null;
            var conv = conversationRepo.GetById(conversationId);
            if (conv is null)
            {
                errmsg = "对话不存在";
                return null;
            }
            var config = configRepo.GetById(conv.AiInstanceConfigId);
            if (config is null || config.GroupId != groupId)
            {
                errmsg = "该对话不属于此团体";
                return null;
            }
            return config;
        }

        private List<ConfigUsageSummary> FillUserNames(List<ConfigUsageSummary> ranking)
        {
            if (ranking.Count == 0) return ranking;
            var users = userRepo.CachedItemsByIds(ranking.Select(x => x.UserId).Distinct().ToList());
            ranking.ForEach(x => x.UserName = users.FirstOrDefault(u => u.Id == x.UserId)?.Name ?? "??");
            return ranking;
        }
    }

    public record ConfigUsageSummary(int UserId, int TotalTokens, int CallCount)
    {
        public string? UserName { get; set; }
    }

    public record UsageTrendBucket(string Label, string Range, int TotalTokens, int CallCount);

    public record AiConversationInstanceInfo(int InstanceId, string? InstanceName);

    public class AiUsageRecordViewItem : AiUsageRecord
    {
        public string? UserName { get; set; }
        public string? InstanceName { get; set; }
    }
}
