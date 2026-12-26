using FCloud3.DbContexts;
using FCloud3.Entities.Files;
using FCloud3.Repos.Etc;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Repos.Files
{
    public class CustomStickerRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<CustomSticker>(context, userIdProvider)
    {
        public IQueryable<CustomSticker> OfUser(int userId)
            => Existing.Where(x => x.CreatorUserId == userId);

        public CustomSticker? GetByStorePathName(string storePathName)
            => Existing.FirstOrDefault(x => x.StorePathName == storePathName);

        public int Add(CustomSticker sticker)
        {
            base.Add(sticker);
            return sticker.Id;
        }

        public void Remove(CustomSticker sticker)
            => base.Remove(sticker);
    }
}
