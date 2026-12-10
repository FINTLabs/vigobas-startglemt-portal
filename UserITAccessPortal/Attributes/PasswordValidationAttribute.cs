using System;
using System.ComponentModel.DataAnnotations;
using System.Configuration;
using System.Text.RegularExpressions;
using VigoBAS_Start.Configuration;

namespace VigoBAS_Start.Attributes
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public sealed class PasswordValidationAttribute : ValidationAttribute
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        protected override ValidationResult IsValid(object value, ValidationContext context)
        {
            if (!(value is string password) || string.IsNullOrWhiteSpace(password))
                return new ValidationResult("Angi passord");

            if (password.Length > 256)
                return new ValidationResult("Passordet kan ikke ha mer enn 256 tegn.");

            try
            {
                var rules = ConfigurationManager.GetSection("passwordValidation") as PasswordValidationSection;
                if (rules?.Instances == null || rules.Instances.Count == 0)
                    return new ValidationResult("Passordreglene er utilgjengelige.");

                foreach (PasswordValidationInstanceElement rule in rules.Instances)
                {
                    if (!Regex.IsMatch(password, rule.Regex, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                        return new ValidationResult(string.IsNullOrEmpty(rule.ErrorMessage) ? "Passordet oppfyller ikke kravene." : rule.ErrorMessage);
                }

                return ValidationResult.Success;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is ConfigurationErrorsException || exception is RegexMatchTimeoutException)
            {
                Logger.Error("Kunne ikke evaluere passordreglene.");
                return new ValidationResult("Passordreglene er utilgjengelige.");
            }
        }
    }
}
