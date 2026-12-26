using FCloud3.App.Services.Filters;
using FCloud3.App.Utils;
using FCloud3.Services.Files;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Files
{
    [Authorize]
    public class CustomStickerController(CustomStickerService customStickerService) : Controller
    {
        [UserTypeRestricted]
        public IActionResult Index()
        {
            return this.ApiResp(customStickerService.ListMine());
        }

        [UserTypeRestricted]
        public IActionResult Add(IFormFile content)
        {
            if (content is null)
                return this.ApiFailedResp("请选择要上传的图片");
            using Stream stream = content.OpenReadStream();
            int id = customStickerService.AddUpload(stream, content.FileName, out string? errmsg);
            if (id == 0)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(id);
        }

        [UserTypeRestricted]
        public IActionResult AddFromMessage([FromBody] CustomStickerFromMessageRequest req)
        {
            int id = customStickerService.AddFromMessage(req.MessageId, req.IsGroup, out string? errmsg);
            if (id == 0)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(id);
        }

        [UserTypeRestricted]
        public IActionResult Delete(int id)
        {
            if (!customStickerService.Delete(id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }
    }

    public class CustomStickerFromMessageRequest
    {
        public int MessageId { get; set; }
        public bool IsGroup { get; set; }
    }
}
