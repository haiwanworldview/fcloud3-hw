using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Messages;
using FCloud3.Entities.Identities;
using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Messages
{
    public class CommentController : Controller
    {
        private readonly CommentService _commentService;
        private readonly HttpUserInfoService _httpUserInfoService;
        public CommentController(CommentService commentService, HttpUserInfoService httpUserInfoService)
        {
            _commentService = commentService;
            _httpUserInfoService = httpUserInfoService;
        }

        [Authorize]
        [UserTypeRestricted]
        [UserActiveOperation]
        public IActionResult Create([FromBody] Comment comment)
        {
            if(!_commentService.Create(comment, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted]
        [UserActiveOperation]
        public IActionResult Report([FromBody] WikiReportRequest req)
        {
            if (!_commentService.ReportWiki(req.WikiId, req.Content, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted]
        [UserActiveOperation]
        public IActionResult UploadImage([FromForm] IFormFile file)
        {
            if (file is null)
                return this.ApiFailedResp("请选择要发送的图片");
            using var stream = file.OpenReadStream();
            if (!_commentService.TryUploadImage(stream, file.Length, file.FileName,
                    out string storePath, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(new { path = storePath });
        }

        [Authorize]
        [UserTypeRestricted]
        public IActionResult Image(string path)
        {
            if (!_commentService.TryReadImage(path, out Stream? stream, out string mimeType, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return File(stream!, mimeType);
        }

        public class WikiReportRequest
        {
            public int WikiId { get; set; }
            public string? Content { get; set; }
        }

        [Authorize]
        [UserTypeRestricted]
        [UserActiveOperation]
        public IActionResult ReportComment([FromBody] CommentReportRequest req)
        {
            if (!_commentService.ReportComment(req.CommentId, req.Content, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public class CommentReportRequest
        {
            public int CommentId { get; set; }
            public string? Content { get; set; }
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult SetHidden([FromBody] SetHiddenRequest req)
        {
            if (!_commentService.SetHidden(req.Id, req.Hidden, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public class SetHiddenRequest
        {
            public int Id { get; set; }
            public bool Hidden { get; set; }
        }

        [Authorize]
        [UserTypeRestricted]
        [UserActiveOperation]
        [PasswordConfirmed]
        public IActionResult Hide(int id)
        {
            bool isAdmin = _httpUserInfoService.IsAdmin;
            if (!_commentService.HideComment(id, isAdmin, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public IActionResult View(CommentTargetType type, int objId)
        {
            return this.ApiResp(_commentService.View(type, objId));
        }
    }
}
