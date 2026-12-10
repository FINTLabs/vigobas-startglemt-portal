using VigoBAS_Start.IDMServices.ActivationCodes;
using VigoBAS_Start.Models;

namespace VigoBAS_Start.DataAccess
{
    public class ActivationCodesRepository
    {
        public ActivationCodesResponse SetAndSendActivationCode(string username)
        {
#if DEBUG
            if (LocalDemo.Enabled)
            {
                if (!LocalDemo.IsDemoAccount(username))
                    return new ActivationCodesResponse();

                LocalDemo.IssueRecoveryCode();
                return new ActivationCodesResponse { Success = true };
            }
#endif
            ActivationCodesResponse response;
            using (var client = new ActivationCodesClient())
            {
                var user = client.GetUserByUsername(username);
                response = ValidateUserInfo(user);
                if (!response.Success)
                {
                    return response;
                }
                client.SetAndSendActivationCode(username, ActivationCodesActivationCodeType.Glemt);
            }
            return response;
        }

        public ActivationCodesResponse ValidateActivationCodeStart(string username, string activationCode)
        {
#if DEBUG
            if (LocalDemo.Enabled)
                return new ActivationCodesResponse { Success = LocalDemo.IsDemoAccount(username) && activationCode == "123456" };
#endif
            using (var client = new ActivationCodesClient())
            {
                var user = client.GetUserByUsername(username);
                var response = ValidateUserInfoStart(user);
                if (!response.Success)
                {
                    return response;
                }
                if (!client.ValidateActivationCode(username, activationCode, ActivationCodesActivationCodeType.Start))
                {
                    response.PropertyName = "Code";
                    response.ErrorMessage = "Aktiveringskoden er feil.";
                    response.Success = false;
                    return response;
                }
                response.Success = true;
                return response;
            }
        }
        private static ActivationCodesResponse ValidateUserInfoStart(Profile user)
        {
            var response = new ActivationCodesResponse { Success = false };
            if (user == null)
            {
                response.PropertyName = "Username";
                response.ErrorMessage = "Fant ikke bruker.";
                return response;
            }

            response.Success = true;
            return response;
        }

        private static ActivationCodesResponse ValidateUserInfo(Profile user)
        {
            var response = new ActivationCodesResponse {Success = false};
            if (user == null)
            {
                response.PropertyName = "Username";
                response.ErrorMessage = "Fant ikke bruker.";
                return response;
            }

            response.IsCellPhoneMissing = string.IsNullOrEmpty(string.Join("",  user.PrivateMobile, user.PrivatePhone, user.WorkPhone, user.WorkMobile));
            response.Success = true;

            return response;
        }

        public bool ValidateActivationCodeForgotten(string username, string activationCode)
        {
#if DEBUG
            if (LocalDemo.Enabled)
                return LocalDemo.ValidateRecoveryCode(username, activationCode);
#endif
            using (var client = new ActivationCodesClient())
            {
                return client.ValidateActivationCode(username, activationCode, ActivationCodesActivationCodeType.Glemt);
            }
        }

        public void SetActiveDirectoryPassword(string username, string password, ActivationCodesActivationCodeType activationType)
        {
#if DEBUG
            if (LocalDemo.Enabled)
                return;
#endif
            using (var client = new ActivationCodesClient())
            {
                client.SetActiveDirectoryPassword(username, password, activationType);
            }
        }

        public void SendUsernameBySms(string phoneNumber)
        {
#if DEBUG
            if (LocalDemo.Enabled)
                return;
#endif
            using (var client = new ActivationCodesClient())
            {
                client.GetUsername(phoneNumber);
            }
        }

        public Profile GetProfileByPhoneNumber(string phoneNumber)
        {
#if DEBUG
            if (LocalDemo.Enabled)
                return phoneNumber == LocalDemo.Telephone ? new Profile { Username = LocalDemo.Username } : null;
#endif
            using (var client = new ActivationCodesClient())
            {
                return client.GetUserByPhonenumber(phoneNumber);
            }
        }
    }
}
