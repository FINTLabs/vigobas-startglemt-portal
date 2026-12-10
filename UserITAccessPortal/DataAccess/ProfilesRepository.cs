using System.Linq;
using VigoBAS_Start.IDMServices.Profiles;

namespace VigoBAS_Start.DataAccess
{
    public class ProfilesRepository
    {
        public Profile GetProfile(string username)
        {
#if DEBUG
            if (LocalDemo.Enabled)
                return LocalDemo.IsDemoAccount(username)
                    ? new Profile
                    {
                        UserType = "student",
                        PrivatePhone = LocalDemo.Telephone,
                        SocialSecurityNumber = LocalDemo.PersonalNumber
                    }
                    : null;
#endif
            using(var client = new ProfilesClient())
            {
                return client.Get(username);
            }
        }

        public void SetProfilePictureFlags(string username, bool canUseExternal, bool canUseInternal)
        {
#if DEBUG
            if (LocalDemo.Enabled)
                return;
#endif
            using (var client = new ProfilesClient())
            {
                var profilePicture = new ProfilePicture
                {
                   Username = username,
                   Attachment = new Attachment
                   {
                       CanUseExternal = canUseExternal,
                       CanUseInternal = canUseInternal
                   }
                };
                client.ModifyProfilePictureFlags(profilePicture);
            }
        }
    }
}
