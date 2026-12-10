using System;
using Microsoft.Owin;
using Microsoft.Owin.Security.Cookies;
using Owin;

[assembly: OwinStartup(typeof(VigoBAS_Start.Startup))]
namespace VigoBAS_Start
{
    public class Startup
    {
        internal const string ApplicationCookie = "ApplicationCookie";

        public void Configuration(IAppBuilder app)
        {
            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {                
                AuthenticationType = Startup.ApplicationCookie,
                LoginPath = new PathString("/"),
                ReturnUrlParameter = "",
                ExpireTimeSpan = TimeSpan.FromMinutes(10),
                SlidingExpiration = false,
                CookieHttpOnly = true,
                CookieSameSite = SameSiteMode.Lax,
                CookieSecure = LocalDemo.Enabled ? CookieSecureOption.SameAsRequest : CookieSecureOption.Always,
                Provider = new CookieAuthenticationProvider()
            });
        }
    }
}
