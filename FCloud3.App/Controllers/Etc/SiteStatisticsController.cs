using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Etc
{
    public class SiteStatisticsController(SiteStatisticsService siteStatisticsService) : Controller
    {
        private readonly SiteStatisticsService _siteStatisticsService = siteStatisticsService;

        public IActionResult Get()
        {
            return this.ApiResp(_siteStatisticsService.Get());
        }
    }
}
