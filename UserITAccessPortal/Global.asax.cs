using Newtonsoft.Json;
using System.Security.Claims;
using System.Web.Helpers;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;

namespace VigoBAS_Start
{
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
            AntiForgeryConfig.UniqueClaimTypeIdentifier = ClaimTypes.NameIdentifier;
            AntiForgeryConfig.RequireSsl = !LocalDemo.Enabled;
            JsonConvert.DefaultSettings = () => new JsonSerializerSettings { MaxDepth = 128 };
        }

        protected void Application_BeginRequest()
        {
            if (LocalDemo.Enabled && !Request.IsLocal)
            {
                Response.StatusCode = 403;
                Context.ApplicationInstance.CompleteRequest();
                return;
            }

            // CaptchaMvc requires a referrer when the browser requests its image.
            Response.Headers["Referrer-Policy"] = "same-origin";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            if (Request.IsSecureConnection)
                Response.Headers["Strict-Transport-Security"] = "max-age=31536000";
        }
    }
}
