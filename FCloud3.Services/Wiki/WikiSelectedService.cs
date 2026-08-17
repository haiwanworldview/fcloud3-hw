using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Wiki.Support;
using Newtonsoft.Json;

namespace FCloud3.Services.Wiki
{
    public class WikiSelectedService(
        WikiSelectedRepo wikiSelectedRepo,
        WikiItemRepo wikiItemRepo,
        UserRepo userRepo,
        WikiCoverService wikiCoverService)
    {
        public List<WikiSelectedDto> GetList()
        {
            var items = (
                from w in wikiItemRepo.Existing
                from ws in wikiSelectedRepo.Existing
                from u in userRepo.Existing
                where ws.WikiItemId == w.Id
                where u.Id == ws.CreatorUserId
                orderby ws.Order
                select new WikiSelectedDto()
                {
                    Id = ws.Id,
                    WikiItemId = ws.WikiItemId,
                    Intro = ws.Intro,
                    DropAfterHr = ws.DropAfterHr,
                    CreatorUserId = ws.CreatorUserId,
                    Order = ws.Order,
                    CreatorName = u.Name,
                    WikiTitle = w.Title,
                    Created = ws.Created
                }).ToList();
            var wikiIds = items.ConvertAll(x => x.WikiItemId);
            var potentialCovers = wikiCoverService.GetPotentialCovers(wikiIds);
            var wikiItems = wikiItemRepo.GetRangeByIdsOrdered(wikiIds, x => x.ToDictionary(w => w.Id, w => w));
            var now = DateTime.Now;
            foreach (var item in items)
            {
                double leftHr = item.DropAfterHr - ((now - item.Created).TotalHours);
                item.LeftHr = (int)Math.Floor(leftHr);
                if (item.LeftHr < 0)
                    item.LeftHr = 0;

                var wiki = wikiItems.Find(w => w.Id == item.WikiItemId);
                item.CoverUrl = wikiCoverService.ResolveCoverUrl(wiki, potentialCovers);
            }
            return items;
        }

        public bool Insert(WikiSelectedDto model, out string? errmsg)
        {
            return wikiSelectedRepo.TryInsert(model.WikiItemId, model.Intro, model.DropAfterHr, out errmsg);
        }

        public bool Edit(WikiSelectedDto model, out string? errmsg)
        {
            return wikiSelectedRepo.TryEdit(
                model.Id, model.Intro, model.DropAfterHr, out errmsg);
        }

        public bool Remove(int id, out string? errmsg)
        {
            return wikiSelectedRepo.TryRemove(id, out errmsg);
        }
    }
    
    public class WikiSelectedDto
    {
        public int Id { get; set; }
        public int WikiItemId { get; set; }
        public string? Intro { get; set; }
        public int DropAfterHr { get; set; }
        public int CreatorUserId { get; set; }
        public int Order { get; set; }
            
        public string? CreatorName { get; set; }
        public string? WikiTitle { get; set; }
        public string? CoverUrl { get; set; }
        public int LeftHr { get; set; }
        [JsonIgnore]
        public DateTime Created { get; set; }
    }
}