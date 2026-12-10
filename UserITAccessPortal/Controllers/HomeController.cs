using System.Web.Mvc;

using System.Web;

namespace VigoBAS_Start.Controllers
{
    public class HomeController : Controller
    {
        public ActionResult Index()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Cancel()
        {
            HttpContext.GetOwinContext().Authentication.SignOut(Startup.ApplicationCookie);
            Session.Abandon();
            return RedirectToAction(nameof(Index));
        }
    }
}
