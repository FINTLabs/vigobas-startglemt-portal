using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VigoBAS_Start
{
    public class PhoneNumber : IEquatable<PhoneNumber>
    {
        public const string DefaultCountryCode = "47";

        static string[] TwoDigitCountryCodes = {
            "20", "27",
            "30", "31", "32", "33", "34", "36", "39",
            "40", "41", "43", "44", "45", "46", "47", "48", "49",
            "51", "52", "53", "54", "55", "56", "57", "58",
            "60", "61", "62", "63", "64", "65", "66",
            "81", "82", "83", "84", "86", "89",
            "90", "91", "92", "93", "94", "95"
        };

        private string CountryCode { get; set; }

        private string LocalNumber { get; set; }

        public static PhoneNumber Parse(string number)
        {
            number = Regex.Replace(number, @"[^\+\d]", "");
            if (number.Length == 0)
                throw new FormatException("Telefonnummeret inneholder ingen sifre.");

            if (number.StartsWith("+") || number.StartsWith("00"))
            {
                number = number.TrimStart('0', '+');
                if (number.Length == 0)
                    throw new FormatException("Telefonnummeret mangler landskode.");

                int localNumberStartIndex;
                if (number[0] == '1' || number[0] == '7')
                    localNumberStartIndex = 1;
                else if (TwoDigitCountryCodes.Any(cc => number.StartsWith(cc)))
                    localNumberStartIndex = 2;
                else
                    localNumberStartIndex = 3;

                if (number.Length <= localNumberStartIndex)
                    throw new FormatException("Telefonnummeret mangler et nummer etter landskoden.");

                return new PhoneNumber
                {
                    CountryCode = number.Substring(0, localNumberStartIndex),
                    LocalNumber = number.Substring(localNumberStartIndex)
                };
            }

            return new PhoneNumber { LocalNumber = number };
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as PhoneNumber);
        }

        public bool Equals(PhoneNumber other)
        {
            if (other is null)
                return false;

            var countryCode = CountryCode ?? DefaultCountryCode;
            var otherCountryCode = other.CountryCode ?? DefaultCountryCode;
            return countryCode == otherCountryCode && LocalNumber == other.LocalNumber;
        }

        public override int GetHashCode()
        {
            return LocalNumber.GetHashCode();
        }

        public static bool operator ==(PhoneNumber left, PhoneNumber right)
        {
            return EqualityComparer<PhoneNumber>.Default.Equals(left, right);
        }

        public static bool operator !=(PhoneNumber left, PhoneNumber right)
        {
            return !(left == right);
        }
    }
}
