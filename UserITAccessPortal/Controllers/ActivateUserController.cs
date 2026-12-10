using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Web;
using System.Web.Mvc;
using System.Web.UI;
using Microsoft.Owin.Security;
using VigoBAS_Start.DataAccess;
using VigoBAS_Start.IDMServices.ActivationCodes;
using VigoBAS_Start.Models;
using CaptchaMvc.HtmlHelpers;
using System.Web.WebPages;

namespace VigoBAS_Start.Controllers
{
    [OutputCache(NoStore = true, Location = OutputCacheLocation.None, Duration = 0)]
    public class ActivateUserController : Controller
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private AccountFlow Flow => Session[AccountFlow.SessionKey] as AccountFlow;
        private readonly ActivationCodesRepository _activationCodesRepository;
        private Dictionary<string, List<ProgresStep>> AllSteps = new Dictionary<string, List<ProgresStep>>()
        {
            ["student"] = new List<ProgresStep> { 
                new ProgresStep{ID = nameof(ValidateUserAndCode), Current = true, Description = "Skriv inn brukernavn og kode"},
                new ProgresStep{ID = nameof(VerifyPhoneNumber), Description = "Verifiser telefonnummer"},
                new ProgresStep{ID = nameof(VerifyPersonalNumber), Description = "Verifiser fødselsnummer"},
                new ProgresStep{ID = nameof(AcceptRegulation), Description = "Aksepter IT-reglement"},
                new ProgresStep{ID = nameof(AcceptImageUse), Description = "Godkjenn bruk av bilder"},
                new ProgresStep{ID = nameof(CreatePassword), Description = "Lag passord"}
            },
            ["employee"] = new List<ProgresStep> { 
                new ProgresStep{ID = nameof(ValidateUserAndCode), Current = true, Description = "Skriv inn brukernavn og kode"},
                new ProgresStep{ID = nameof(VerifyPhoneNumber), Description = "Verifiser telefonnummer"},
                new ProgresStep{ID = nameof(VerifyPersonalNumber), Description = "Verifiser fødselsnummer"},
                new ProgresStep{ID = nameof(AcceptRegulation), Description = "Aksepter IT-reglement"},
                new ProgresStep{ID = nameof(AcceptImageUse), Description = "Godkjenn bruk av bilder"},
                new ProgresStep{ID = nameof(CreatePassword), Description = "Lag passord"}
            },
        };
        private readonly ProfilesRepository _profilesRepository;

        public ActivateUserController()
        {
            _activationCodesRepository = new ActivationCodesRepository();
            _profilesRepository = new ProfilesRepository();
            ReadStepConfig();
        }

        private void ReadStepConfig()
        {
            foreach (var userType in new String[] { "student", "employee" })
            {
                if (SkipStep(ReadConfigVal("ShowAcceptImageUse"), userType)) AllSteps[userType].RemoveAll(step => step.ID == nameof(AcceptImageUse));
                if (SkipStep(ReadConfigVal("ShowAcceptRegulation"), userType)) AllSteps[userType].RemoveAll(step => step.ID == nameof(AcceptRegulation));
                if (SkipStep(ReadConfigVal("ShowPhoneVerification"), userType)) AllSteps[userType].RemoveAll(step => step.ID == nameof(VerifyPhoneNumber));
                if (SkipStep(ReadConfigVal("ShowPersonalNumberVerification"), userType)) AllSteps[userType].RemoveAll(step => step.ID == nameof(VerifyPersonalNumber));
            }

        }

        // GET
        public ActionResult Index()
        {
            return View();
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ValidateUserAndCode(ActivateUserModel model)
        {
            if (ReadConfigVal("UseCaptchaActivateUser").AsBool() == true)
            {
                if (!this.IsCaptchaValid("Captcha is not valid"))
                {
                    ModelState.AddModelError("", "Feil Captchakode");
                    return View("Index", model);
                }
            }

            if (string.IsNullOrWhiteSpace(model.Username) || string.IsNullOrWhiteSpace(model.Code) || !ModelState.IsValidField("Username") || !ModelState.IsValidField("Code"))
            {
                return View("Index", model);
            }
            try
            {
                ClearAuthorization();
                if (!AccountAttemptLimit.Shared.TryTake("activate", model.Username, Request.UserHostAddress, 5, 60, DateTime.UtcNow))
                {
                    ModelState.AddModelError("", "For mange forsøk. Prøv igjen senere.");
                    return View("Index", model);
                }
                var result = _activationCodesRepository.ValidateActivationCodeStart(model.Username, model.Code);

                if (!result.Success)
                {
                    ModelState.AddModelError("", "Brukernavnet eller aktiveringskoden kunne ikke godkjennes.");
                    return View("Index", model);
                }
                try
                {
                    var userData = _profilesRepository.GetProfile(model.Username);
                    model.UserType = userData.UserType.ToLower();
                    Session["steps"] = AllSteps[model.UserType];
                    Session["activationUserType"] = model.UserType;
                }
                catch (Exception)
                {
                    Logger.Warn("IDM svarte ikke som forventet under kontoaktivering.");
                    ModelState.AddModelError("", "Problemer med å hente ut brukerdata");
                    return View("Index", model);
                }

                var flow = new AccountFlow(model.Username, AccountFlow.Activation, nameof(ValidateUserAndCode), DateTime.UtcNow);
                Session[AccountFlow.SessionKey] = flow;
                var ident =
                    new ClaimsIdentity(
                        new[]
                        {
                            new Claim(ClaimTypes.NameIdentifier, model.Username),
                            new Claim(ClaimTypes.Name, model.Username),
                            new Claim(AccountFlow.ClaimType, flow.Id)
                        }, Startup.ApplicationCookie);

                HttpContext.GetOwinContext()
                    .Authentication.SignIn(
                        new AuthenticationProperties
                        {
                            IsPersistent = false
                        }, ident);
                var nextStep = NextStep();

                return RedirectToAction(nextStep);
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet under kontoaktivering.");
                ModelState.AddModelError("", "Kunne ikke aktivere bruker.");
                return View("Index", model);
            }
        }

        private string NextStep()
        {
            var allSteps = (List<ProgresStep>) Session["steps"];
            var nextIndex = allSteps.FindIndex(step => step.Current) + 1;
            allSteps[nextIndex - 1].Current = false;
            allSteps[nextIndex].Current = true;
            Flow.MoveTo(allSteps[nextIndex].ID);
            return Flow.Step;
        }

        // GET
        [Authorize]
        public ActionResult AcceptRegulation()
        {
            if (!CanAct(nameof(AcceptRegulation)))
                return LogoutAndReturnToIndex();

            SetRegulationUrl();
            return View(new ActivateUserModel());
        }

        private void SetRegulationUrl()
        {
            var userType = (string)Session["activationUserType"];
            ViewBag.ITRegulationUrl = Url.Content("~/Static/it-regulations-" + userType + ".pdf");
        }
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult AcceptRegulation(ActivateUserModel model)
        {
            if (!CanAct(nameof(AcceptRegulation)))
                return LogoutAndReturnToIndex();

            if (!model.AcceptedRegulation || !ModelState.IsValidField("AcceptedRegulation"))
            {
                SetRegulationUrl();
                return View("AcceptRegulation", model);
            }

            return RedirectToAction(NextStep());
        }

        // GET
        [Authorize]
        public ActionResult AcceptImageUse()
        {
            return CanAct(nameof(AcceptImageUse)) ? View(new ActivateUserModel()) : LogoutAndReturnToIndex();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult AcceptImageUse(ActivateUserModel model)
        {
            if (!CanAct(nameof(AcceptImageUse)))
                return LogoutAndReturnToIndex();

            try
            {
                _profilesRepository.SetProfilePictureFlags(Flow.Username, model.CanUseExternal, model.CanUseInternal);
                return RedirectToAction(NextStep());
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet under kontoaktivering.");
                ModelState.AddModelError("", "Kunne ikke lagre bildeinnstillinger.");
            }
            return View("AcceptImageUse", model);
        }

        // GET
        [Authorize]
        public ActionResult CreatePassword()
        {
            return CanAct(nameof(CreatePassword)) ? View(new ActivateUserModel()) : LogoutAndReturnToIndex();
        }


        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult CreatePassword(ActivateUserModel model)
        {
            if (!CanAct(nameof(CreatePassword)))
                return LogoutAndReturnToIndex();

            if (string.IsNullOrWhiteSpace(model.NewPassword) || model.NewPassword != model.ConfirmPassword ||
                !ModelState.IsValidField("NewPassword") || !ModelState.IsValidField("ConfirmPassword"))
            {
                return View("CreatePassword", new ActivateUserModel());
            }
            var flow = Flow;
            flow.Consume();
            ClearAuthorization();
            try
            {
                _activationCodesRepository.SetActiveDirectoryPassword(flow.Username, model.NewPassword, ActivationCodesActivationCodeType.Start);
                TempData[nameof(ActivateUserController)] = true;
                return RedirectToAction(nameof(Finished));
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet ved aktivering.");
                ModelState.AddModelError("", "Kunne ikke bekrefte passordbyttet. Start på nytt.");
                return View("Index", new ActivateUserModel());
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult VerifyPhoneNumber(ActivateUserModel model)
        {
            if (!CanAct(nameof(VerifyPhoneNumber)))
                return LogoutAndReturnToIndex();

            if (string.IsNullOrWhiteSpace(model.PhoneNumber) || !ModelState.IsValidField("PhoneNumber"))
            {
                return View("VerifyPhoneNumber", model);
            }
            try
            {
                if (!CanVerifyProfile("activation-phone"))
                    return View("VerifyPhoneNumber", model);

                var profile = _profilesRepository.GetProfile(Flow.Username);
                if (PhoneNumbersAreEqual(model.PhoneNumber, profile.PrivatePhone) || PhoneNumbersAreEqual(model.PhoneNumber, profile.WorkMobile))
                {

                    return RedirectToAction(NextStep());
                }
                else
                {
                    ModelState.AddModelError("", "Telefonnummeret du oppga stemmer ikke med det vi har registrert.");
                }
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet under kontoaktivering.");
                ModelState.AddModelError("", "Kunne ikke verifisere telefonnummer");
            }
            return View("VerifyPhoneNumber", model);
        }

        private bool PhoneNumbersAreEqual(string phoneNumber, string otherPhoneNumber)
        {
            if(String.IsNullOrEmpty(phoneNumber) || String.IsNullOrEmpty(otherPhoneNumber))
            {
                return false;
            }
            return PhoneNumber.Parse(phoneNumber) == PhoneNumber.Parse(otherPhoneNumber);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult VerifyPersonalNumber(ActivateUserModel model)
        {
            if (!CanAct(nameof(VerifyPersonalNumber)))
                return LogoutAndReturnToIndex();

            if (string.IsNullOrWhiteSpace(model.PersonalNumber) || !ModelState.IsValidField("PersonalNumber"))
            {
                return View("VerifyPersonalNumber", model);
            }
            try
            {
                if (!CanVerifyProfile("activation-personal-number"))
                    return View("VerifyPersonalNumber", model);

                var profile = _profilesRepository.GetProfile(Flow.Username);
                if (!string.IsNullOrEmpty(model.PersonalNumber) && model.PersonalNumber == profile.SocialSecurityNumber)
                {

                    return RedirectToAction(NextStep());
                }
                else
                {
                    ModelState.AddModelError("", "Fødselsnummeret du oppga stemmer ikke med det vi har lagret");
                }
            }
            catch (Exception)
            {
                Logger.Warn("IDM svarte ikke som forventet under kontoaktivering.");
                ModelState.AddModelError("", "Kunne ikke verifisere fødselsnummer");
            }
            return View("VerifyPersonalNumber", model);
        }

        // GET
        [Authorize]
        public ActionResult VerifyPersonalNumber()
        {
            return CanAct(nameof(VerifyPersonalNumber)) ? View(new ActivateUserModel()) : LogoutAndReturnToIndex();
        }

        // GET
        [Authorize]
        public ActionResult VerifyPhoneNumber()
        {
            return CanAct(nameof(VerifyPhoneNumber)) ? View(new ActivateUserModel()) : LogoutAndReturnToIndex();
        }


        [HttpGet]
        public ActionResult Finished()
        {
            return TempData[nameof(ActivateUserController)] is true ? (ActionResult)View() : RedirectToAction(nameof(Index));
        }

        private bool CanAct(string step)
        {
            var identity = User.Identity as ClaimsIdentity;
            return Flow?.CanAct(AccountFlow.Activation, step, identity?.Name,
                identity?.FindFirst(AccountFlow.ClaimType)?.Value, DateTime.UtcNow) == true;
        }

        private bool CanVerifyProfile(string operation)
        {
            if (AccountAttemptLimit.Shared.TryTake(operation, Flow.Username, Request.UserHostAddress, 5, 60, DateTime.UtcNow))
                return true;

            ModelState.AddModelError("", "For mange forsøk. Prøv igjen senere.");
            return false;
        }

        private void ClearAuthorization()
        {
            Session.Remove(AccountFlow.SessionKey);
            Session.Remove("steps");
            Session.Remove("activationUserType");
            HttpContext.GetOwinContext().Authentication.SignOut(Startup.ApplicationCookie);
        }

        private ActionResult LogoutAndReturnToIndex()
        {
            ClearAuthorization();
            return RedirectToAction(nameof(Index));
        }

        private bool SkipStep(string configVal, string userType)
        {
            if (configVal.ToLower() == "all" || configVal.ToLower() == userType?.ToLower())
                return false;
            else
                return true;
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
