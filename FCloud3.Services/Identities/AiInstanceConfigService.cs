using FCloud3.Entities.Ai;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Identities;
using FCloud3.Services.Ai;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Services.Identities
{
    public class AiInstanceConfigService(
        AiInstanceConfigRepo repo,
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        UserRepo userRepo,
        IAiApiKeyEncryption apiKeyEncryption,
        IOperatingUserIdProvider userIdProvider)
    {
        private readonly int _userId = userIdProvider.Get();

        public AiInstanceConfig? GetConfig(int id, bool bypassGroupMemberCheck, out string? errmsg)
        {
            errmsg = null;
            var config = repo.Existing.AsNoTracking().FirstOrDefault(x => x.Id == id);
            if (config is null)
            {
                errmsg = "找不到该 AI 实例";
                return null;
            }
            if (!bypassGroupMemberCheck)
            {
                var relation = userToGroupRepo.GetRelation(config.GroupId, _userId);
                if (relation is null || !relation.Type.IsFormalMember())
                {
                    errmsg = "你不是该团体成员";
                    return null;
                }
            }
            if (!string.IsNullOrEmpty(config.ApiKey))
                config.ApiKey = apiKeyEncryption.Decrypt(config.ApiKey);
            return config;
        }

        public List<AiInstanceConfigSummary> GetMyAvailableInstances()
        {
            var myGroupIds = userToGroupRepo.Existing
                .FilterFormalMember()
                .Where(x => x.UserId == _userId)
                .Select(x => x.GroupId)
                .ToList();

            var configs = repo.Existing
                .Where(x => myGroupIds.Contains(x.GroupId) && x.Enabled)
                .ToList();

            var groupNames = userGroupRepo.Existing
                .Where(x => configs.Select(c => c.GroupId).Contains(x.Id))
                .ToDictionary(x => x.Id, x => x.Name);

            return configs.Select(x =>
            {
                var ext = AiInstanceExtendedConfig.FromJson(x.ExtendedConfig);
                return new AiInstanceConfigSummary(
                    x.Id,
                    x.GroupId,
                    groupNames.GetValueOrDefault(x.GroupId),
                    x.InstanceName,
                    ext.DefaultModelName,
                    ext.AvailableModels,
                    ext.SystemPrompt,
                    x.Enabled
                );
            }).ToList();
        }

        public List<AiInstanceConfigSummary> GetListByGroupId(int groupId)
        {
            var groupName = userGroupRepo.GetById(groupId)?.Name;
            var listOfGroup = repo.Existing
                .OrderByDescending(x => x.Id)
                .Where(x => x.GroupId == groupId)
                .ToList();
            return listOfGroup.ConvertAll(x =>
            {
                var summary = ConvertToSummary(x);
                summary.GroupName = groupName;
                return summary;
            });
        }

        public List<AiInstanceConfigSummary> GetListOfAll()
        {
            var listQuery =
                from a in repo.Existing
                join g in userGroupRepo.Existing
                on a.GroupId equals g.Id
                orderby a.Id descending
                select new
                {
                    GroupName = g.Name,
                    Config = a
                };
            var list = listQuery.ToList();
            return list.ConvertAll(x =>
            {
                var summary = ConvertToSummary(x.Config);
                summary.GroupName = x.GroupName;
                return summary;
            });
        }

        private static AiInstanceConfigSummary ConvertToSummary(AiInstanceConfig x)
        {
            var ext = AiInstanceExtendedConfig.FromJson(x.ExtendedConfig);
            return new AiInstanceConfigSummary(
                x.Id,
                x.GroupId,
                GroupName: null,
                x.InstanceName,
                ext.DefaultModelName,
                ext.AvailableModels,
                ext.SystemPrompt,
                x.Enabled
            );
        }

        public record struct AiInstanceConfigSummary(
            int Id,
            int GroupId,
            string? GroupName,
            string? InstanceName,
            string? DefaultModelName,
            List<string> AvailableModels,
            string? SystemPrompt,
            bool Enabled);

        public bool SetConfig(AiInstanceConfig model, out string? errmsg)
        {
            int groupId;
            AiInstanceConfig? config;

            if (model.Id > 0)
            {
                config = repo.GetById(model.Id);
                if (config is null)
                {
                    errmsg = "找不到该 AI 实例";
                    return false;
                }
                groupId = config.GroupId;
            }
            else
            {
                groupId = model.GroupId;
                config = null;
            }

            var group = userGroupRepo.GetById(groupId);
            if (group is null)
            {
                errmsg = "团体不存在";
                return false;
            }
            var isSuperAdmin = (userRepo.CachedItemById(_userId)?.Type ?? UserType.Tourist) >= UserType.SuperAdmin;
            if (group.OwnerUserId != _userId && !isSuperAdmin)
            {
                errmsg = "仅团体所有者或超级管理员可以修改 AI 配置";
                return false;
            }

            var ext = AiInstanceExtendedConfig.FromJson(model.ExtendedConfig);
            if (ext.SelectionHeadTruncateChars < 0 || ext.SelectionTailTruncateChars < 0 ||
                (ext.SelectionHeadTruncateChars == 0) != (ext.SelectionTailTruncateChars == 0))
            {
                errmsg = "选区头部/尾部截断字符数必须同时为 0（不截断）或同时为正数";
                return false;
            }

            if (config is null)
            {
                if (string.IsNullOrWhiteSpace(model.ApiKey))
                {
                    errmsg = "新建实例必须填写 API Key";
                    return false;
                }
                config = new AiInstanceConfig
                {
                    GroupId = groupId,
                    InstanceName = model.InstanceName,
                    ApiKey = apiKeyEncryption.Encrypt(model.ApiKey),
                    Enabled = model.Enabled,
                    DefaultDirId = model.DefaultDirId,
                    ExtendedConfig = model.ExtendedConfig
                };
                return repo.TryAddConfig(config, out errmsg);
            }
            else
            {
                config.InstanceName = model.InstanceName;
                if (!string.IsNullOrWhiteSpace(model.ApiKey))
                    config.ApiKey = apiKeyEncryption.Encrypt(model.ApiKey);
                config.Enabled = model.Enabled;
                config.DefaultDirId = model.DefaultDirId;
                config.ExtendedConfig = model.ExtendedConfig;
                return repo.TryUpdateConfig(config, out errmsg);
            }
        }

        /// <summary>假删除实例（标记 Deleted），历史用量记录保留但不计入统计</summary>
        public bool DeleteConfig(int id, out string? errmsg)
        {
            errmsg = null;
            var config = repo.GetById(id);
            if (config is null)
            {
                errmsg = "找不到该 AI 实例";
                return false;
            }
            var group = userGroupRepo.GetById(config.GroupId);
            if (group is null)
            {
                errmsg = "团体不存在";
                return false;
            }
            var isSuperAdmin = (userRepo.CachedItemById(_userId)?.Type ?? UserType.Tourist) >= UserType.SuperAdmin;
            if (group.OwnerUserId != _userId && !isSuperAdmin)
            {
                errmsg = "仅团体所有者或超级管理员可以删除 AI 实例";
                return false;
            }
            return repo.TryDeleteConfig(id, out errmsg);
        }
    }
}
