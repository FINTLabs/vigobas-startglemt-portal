using System;
using System.Security.Claims;
using System.Web;
using System.Web.Mvc;
using System.Web.UI;
using System.Web.WebPages;
using CaptchaMvc.HtmlHelpers;
using Microsoft.Owin.Security;
using VigoBAS_Start.DataAccess;
using VigoBAS_Start.IDMServices.ActivationCodes;
using VigoBAS_Start.Models;

namespace VigoBAS_Start.Controllers
{
    [OutputCache(NoStore = true, Location = OutputCacheLocation.None, Duration = 0)]
    public class ForgottenPasswordController : Controller
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly ActivationCodesRepository _repository = new ActivationCodesRepository();
        private readonly ProfilesRepository _profilesRepository = new ProfilesRepository();

        private AccountFlow Flow => Session[AccountFlow.SessionKey] as AccountFlow;

        [HttpGet]
        public ActionResult Index()
        {
            return View(new ForgottenPasswordModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SendCode(ForgottenPasswordModel model)
        {
            if (System.Web.Configuration.WebConfigurationManager.AppSettings["UseCaptchaForgottenPassword"].AsBool() &&
                !this.IsCaptchaValid("Captcha is not valid"))
            {
                ModelState.AddModelError("", "Feil Captchakode");
                return View("Index", model);
            }

            if (string.IsNullOrWhiteSpace(model.Username) || !ModelState.IsValidField("Username") ||
                (model.ShowPersonalNumberField && !ModelState.IsValidField("PersonalNumber")) ||
                (model.ShowPhoneNumberField && !ModelState.IsValidField("PhoneNumber")))
            {
                return View("Index", model);
            }

            ClearAuthorization();
            var flow = new AccountFlow(model.Username, AccountFlow.Recovery, nameof(AddCode), DateTime.UtcNow);
            Session[AccountFlow.SessionKey] = flow;
            try
            {
                if (AccountAttemptLimit.Shared.TryTake("recovery-send", flow.Username, Request.UserHostAddress, 3, 30, DateTime.UtcNow))
                {
                    var profile = _profilesRepository.GetProfile(flow.Username);
                    if (profile != null &&
                        (!model.ShowPersonalNumberField || (!string.IsNullOrWhiteSpace(model.PersonalNumber) &&
                            profile.SocialSecurityNumber == model.PersonalNumber)) &&
                        (!model.ShowPhoneNumberField || MatchesPhone(model.PhoneNumber, profile)))
                    {
                        var result = _repository.SetAndSendActivationCode(flow.Username);
                        flow.CodeSent = result.Success;
                    }
                }
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet ved forespørsel om gjenopprettingskode.");
            }

            return RedirectToAction(nameof(AddCode));
        }

        private static bool MatchesPhone(string phoneNumber, IDMServices.Profiles.Profile profile)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return false;

            var number = PhoneNumber.Parse(phoneNumber);
            foreach (var candidate in new[] { profile.WorkPhone, profile.WorkMobile, profile.PrivatePhone, profile.PrivateMobile })
            {
                if (!string.IsNullOrWhiteSpace(candidate) && number == PhoneNumber.Parse(candidate))
                    return true;
            }
            return false;
        }

        [HttpGet]
        public ActionResult AddCode()
        {
            return Flow?.IsAt(AccountFlow.Recovery, nameof(AddCode), DateTime.UtcNow) == true
                ? View(new ForgottenPasswordModel())
                : Restart();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddCode(ForgottenPasswordModel model)
        {
            var flow = Flow;
            if (flow?.IsAt(AccountFlow.Recovery, nameof(AddCode), DateTime.UtcNow) != true)
                return Restart();

            if (string.IsNullOrWhiteSpace(model.Code) || !ModelState.IsValidField("Code"))
                return View(new ForgottenPasswordModel());

            try
            {
                if (AccountAttemptLimit.Shared.TryTake("recovery-verify", flow.Username, Request.UserHostAddress, 5, 60, DateTime.UtcNow) &&
                    flow.CodeSent && _repository.ValidateActivationCodeForgotten(flow.Username, model.Code))
                {
                    flow.MoveTo(nameof(CreatePassword));
                    var identity = new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, flow.Username),
                        new Claim(ClaimTypes.Name, flow.Username),
                        new Claim(AccountFlow.ClaimType, flow.Id)
                    }, Startup.ApplicationCookie);
                    HttpContext.GetOwinContext().Authentication.SignIn(new AuthenticationProperties { IsPersistent = false }, identity);
                    return RedirectToAction(nameof(CreatePassword));
                }
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet ved validering av gjenopprettingskode.");
            }

            ModelState.AddModelError("Code", "Koden kunne ikke godkjennes. Kontroller koden eller prøv igjen senere.");
            return View(new ForgottenPasswordModel());
        }

        private bool CanSetPassword()
        {
            var identity = User.Identity as ClaimsIdentity;
            return Flow?.CanAct(AccountFlow.Recovery, nameof(CreatePassword), identity?.Name,
                identity?.FindFirst(AccountFlow.ClaimType)?.Value, DateTime.UtcNow) == true;
        }

        [HttpGet]
        [Authorize]
        public ActionResult CreatePassword()
        {
            return CanSetPassword() ? View(new ForgottenPasswordModel()) : Restart();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult CreatePassword(ForgottenPasswordModel model)
        {
            if (!CanSetPassword())
                return Restart();

            if (string.IsNullOrWhiteSpace(model.NewPassword) || model.NewPassword != model.ConfirmPassword ||
                !ModelState.IsValidField("NewPassword") || !ModelState.IsValidField("ConfirmPassword"))
                return View(new ForgottenPasswordModel());

            var flow = Flow;
            flow.Consume();
            ClearAuthorization();
            try
            {
                _repository.SetActiveDirectoryPassword(flow.Username, model.NewPassword, ActivationCodesActivationCodeType.Glemt);
                TempData[nameof(ForgottenPasswordController)] = true;
                return RedirectToAction(nameof(Finished));
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet ved passordbytte.");
                ModelState.AddModelError("", "Kunne ikke bekrefte passordbyttet. Start på nytt.");
                return View("Index", new ForgottenPasswordModel());
            }
        }

        [HttpGet]
        public ActionResult Finished()
        {
            return TempData[nameof(ForgottenPasswordController)] is true ? (ActionResult)View() : RedirectToAction(nameof(Index));
        }

        private void ClearAuthorization()
        {
            Session.Remove(AccountFlow.SessionKey);
            Session.Remove("steps");
            Session.Remove("activationUserType");
            HttpContext.GetOwinContext().Authentication.SignOut(Startup.ApplicationCookie);
        }

        private ActionResult Restart()
        {
            ClearAuthorization();
            return RedirectToAction(nameof(Index));
        }
    }
}
