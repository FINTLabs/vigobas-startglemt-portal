using CaptchaMvc.HtmlHelpers;
using System;
using System.Linq;
using System.Web.Mvc;
using System.Web.UI;
using System.Web.WebPages;
using VigoBAS_Start.DataAccess;
using VigoBAS_Start.Models;

namespace VigoBAS_Start.Controllers
{
    [OutputCache(NoStore = true, Location = OutputCacheLocation.None, Duration = 0)]
    public class ForgottenUsernameController : Controller
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly ActivationCodesRepository _repository;
        private readonly ProfilesRepository _profileRepository;

        public ForgottenUsernameController()
        {
            _repository = new ActivationCodesRepository();
            _profileRepository = new ProfilesRepository();
        }

        public ActionResult Index()
        {
            return View(new ForgottenUsernameModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult GetUsername(ForgottenUsernameModel model)
        {
            if (ReadConfigVal("UseCaptchaForgottenUserName").AsBool() == true)
            {
                if (!this.IsCaptchaValid("Captcha is not valid"))
                {
                    ModelState.AddModelError("","Feil Captchakode");
                    return View("Index", model);
                }
            }

            if (string.IsNullOrWhiteSpace(model.PhoneNumber) || !ModelState.IsValidField("PhoneNumber") ||
                (model.ShowPersonalNumberField && !ModelState.IsValidField("PersonalNumber")))
            {
                return View("Index", model);
            }
            try
            {
                var digits = new string(model.PhoneNumber.Where(char.IsDigit).ToArray());
                if (AccountAttemptLimit.Shared.TryTake("username-send", digits, Request.UserHostAddress, 3, 30, DateTime.UtcNow))
                {
                    if (!model.ShowPersonalNumberField || MatchesPersonalNumber(model))
                    {
                        _repository.SendUsernameBySms(model.PhoneNumber);
                    }
                }
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet ved forespørsel om brukernavn.");
            }
            return RedirectToAction(nameof(Finished));
        }

        private bool MatchesPersonalNumber(ForgottenUsernameModel model)
        {
            var username = _repository.GetProfileByPhoneNumber(model.PhoneNumber)?.Username;
            return !string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(model.PersonalNumber) &&
                _profileRepository.GetProfile(username)?.SocialSecurityNumber == model.PersonalNumber;
        }

        [HttpGet]
        public ActionResult Finished()
        {
            return View();
        }
        private string ReadConfigVal(string key)
        {
            var value = System.Web.Configuration.WebConfigurationManager.AppSettings[key];
            if (String.IsNullOrWhiteSpace(value))
                value = "All";
            return value;
        }
    }
}
