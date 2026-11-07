using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Etc
{
        public class FicKitArticleController(FicKitArticleService service) : Controller
            {
                        private readonly FicKitArticleService _service = service;

                                public IActionResult Recent(int count = 5)
                                        {
                                                        return this.ApiResp(_service.GetRecentWorks(count));
                                        }
            }
}
                                        }
            }
}