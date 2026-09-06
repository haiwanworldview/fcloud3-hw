using FCloud3.DbContexts;
using FCloud3.Entities.Ai;
using FCloud3.Repos.Etc;

namespace FCloud3.Repos.Ai
{
    public class AiMessageRepo(FCloudContext context, ICommitingUserIdProvider userIdProvider)
        : RepoBase<AiMessage>(context, userIdProvider)
    {
        public List<AiMessage> GetByConversationId(int conversationId)
            => Existing.Where(x => x.ConversationId == conversationId)
                       .OrderBy(x => x.Order)
                       .ToList();

        public int GetMaxOrder(int conversationId)
            => Existing.Where(x => x.ConversationId == conversationId)
                       .Max(x => (int?)x.Order) ?? 0;

        public bool TryAddMessage(AiMessage message, out string? errmsg)
        {
            TruncateSideEffectFields(message);
            errmsg = null;
            AddAndGetId(message);
            return true;
        }

        private static void TruncateSideEffectFields(AiMessage message)
        {
            var meta = AiMessageGenerationMeta.FromJson(message.GenerationMeta);
            if (meta is null)
                return;
            var truncated = false;
            if (meta.ModelName?.Length > AiMessageGenerationMeta.ModelNameMaxLength)
            {
                meta.ModelName = meta.ModelName[..AiMessageGenerationMeta.ModelNameMaxLength];
                truncated = true;
            }
            if (meta.ErrorMessage?.Length > AiMessageGenerationMeta.ErrorMessageMaxLength)
            {
                meta.ErrorMessage = meta.ErrorMessage[..AiMessageGenerationMeta.ErrorMessageMaxLength];
                truncated = true;
            }
            if (meta.FinishReason?.Length > AiMessageGenerationMeta.FinishReasonMaxLength)
            {
                meta.FinishReason = meta.FinishReason[..AiMessageGenerationMeta.FinishReasonMaxLength];
                truncated = true;
            }
            if (truncated)
                message.GenerationMeta = meta.ToJson();
        }
    }
}
