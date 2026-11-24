using FCloud3.App.Services.Filters;
using FCloud3.Entities.Identities;
using FCloud3.Services.Identities;
using FCloud3.Services.Wiki;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Identities
{
    public class IssueController(
        IssueQueryService issueQueryService,
        WikiViolationService violationService) : Controller
    {
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult List()
        {
            return this.ApiResp(issueQueryService.List());
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult HandleReport([FromBody] HandleReportRequest req)
        {
            if (!issueQueryService.HandleReport(req.ReportId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult HandleViolation([FromBody] HandleViolationRequest req)
        {
            if (!violationService.AdminHandle(req.RecordId, req.Accept, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public class HandleReportRequest
        {
            public int ReportId { get; set; }
        }

        public class HandleViolationRequest
        {
            public int RecordId { get; set; }
            public bool Accept { get; set; }
        }
    }
}
