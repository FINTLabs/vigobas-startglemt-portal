using System.Web.Mvc;

using System.Web;

namespace VigoBAS_Start.Controllers
{
    public class HomeController : Controller
    {
        [HttpGet]
        public ActionResult Index()
        {
            return View();
        }

        [HttpPost]
        [ActionName(nameof(Index))]
        [ValidateAntiForgeryToken]
        public ActionResult Cancel()
        {
            HttpContext.GetOwinContext().Authentication.SignOut(Startup.ApplicationCookie);
            Session.Abandon();
            return Redirect(Url.Content("~/"));
        }
    }
}
