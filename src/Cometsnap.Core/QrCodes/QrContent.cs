using System.Globalization;
using System.Text;

namespace Cometsnap.Core.QrCodes;

/// <summary>
/// What a QR code says. The maker has a few kinds (a link or text, a Wi-Fi network, a contact
/// card...); each one is turned into the text format phones understand. Stored in the settings
/// so the maker opens where it was left.
/// </summary>
public sealed class QrContent
{
    /// <summary>One of <see cref="Kinds"/>.</summary>
    public string Kind { get; set; } = "text";

    public static readonly IReadOnlyList<string> Kinds = ["text", "wifi", "contact", "email", "sms", "phone", "location"];

    // text / link
    public string Text { get; set; } = "";

    // Wi-Fi
    public string WifiName { get; set; } = "";
    public string WifiPassword { get; set; } = "";
    /// <summary>"WPA" (also WPA2/WPA3), "WEP" or "nopass".</summary>
    public string WifiSecurity { get; set; } = "WPA";
    public bool WifiHidden { get; set; }

    // contact card
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Organization { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Website { get; set; } = "";
    public string Address { get; set; } = "";

    // email
    public string EmailTo { get; set; } = "";
    public string EmailSubject { get; set; } = "";
    public string EmailBody { get; set; } = "";

    // text message / phone call
    public string PhoneNumber { get; set; } = "";
    public string SmsBody { get; set; } = "";

    // location
    public string Latitude { get; set; } = "";
    public string Longitude { get; set; } = "";

    public QrContent Clone() => (QrContent)MemberwiseClone();

    /// <summary>The text that goes into the code; empty when there is nothing to encode yet.</summary>
    public string Payload()
    {
        switch (Kind)
        {
            case "wifi":
            {
                if (WifiName.Trim().Length == 0) return "";
                var sec = WifiSecurity is "WEP" or "nopass" ? WifiSecurity : "WPA";
                var sb = new StringBuilder("WIFI:");
                sb.Append("T:").Append(sec).Append(';');
                sb.Append("S:").Append(WifiEscape(WifiName)).Append(';');
                if (sec != "nopass" && WifiPassword.Length > 0) sb.Append("P:").Append(WifiEscape(WifiPassword)).Append(';');
                if (WifiHidden) sb.Append("H:true;");
                sb.Append(';');
                return sb.ToString();
            }
            case "contact":
            {
                if (string.Join("", FirstName, LastName, Organization, Phone, Email, Website).Trim().Length == 0) return "";
                var sb = new StringBuilder();
                sb.Append("BEGIN:VCARD\nVERSION:3.0\n");
                sb.Append("N:").Append(CardEscape(LastName.Trim())).Append(';').Append(CardEscape(FirstName.Trim())).Append(";;;\n");
                var full = $"{FirstName.Trim()} {LastName.Trim()}".Trim();
                sb.Append("FN:").Append(CardEscape(full.Length > 0 ? full : Organization.Trim())).Append('\n');
                Line(sb, "ORG", Organization);
                Line(sb, "TITLE", JobTitle);
                Line(sb, "TEL;TYPE=CELL", Phone);
                Line(sb, "EMAIL", Email);
                Line(sb, "URL", Website);
                if (Address.Trim().Length > 0) sb.Append("ADR:;;").Append(CardEscape(Address.Trim())).Append(";;;;\n");
                sb.Append("END:VCARD");
                return sb.ToString();
            }
            case "email":
            {
                if (EmailTo.Trim().Length == 0) return "";
                var q = new List<string>();
                if (EmailSubject.Length > 0) q.Add("subject=" + Uri.EscapeDataString(EmailSubject));
                if (EmailBody.Length > 0) q.Add("body=" + Uri.EscapeDataString(EmailBody));
                return "mailto:" + EmailTo.Trim() + (q.Count > 0 ? "?" + string.Join("&", q) : "");
            }
            case "sms":
            {
                var n = CleanNumber(PhoneNumber);
                if (n.Length == 0) return "";
                return SmsBody.Length > 0 ? $"SMSTO:{n}:{SmsBody}" : $"SMSTO:{n}";
            }
            case "phone":
            {
                var n = CleanNumber(PhoneNumber);
                return n.Length == 0 ? "" : "tel:" + n;
            }
            case "location":
            {
                if (!TryCoordinate(Latitude, 90, out var lat) || !TryCoordinate(Longitude, 180, out var lon)) return "";
                return string.Create(CultureInfo.InvariantCulture, $"geo:{lat:0.######},{lon:0.######}");
            }
            default:
                return Text.Trim().Length == 0 ? "" : Text;
        }
    }

    /// <summary>Wi-Fi codes escape \ ; , : and " with a backslash.</summary>
    public static string WifiEscape(string s)
    {
        var sb = new StringBuilder(s.Length + 4);
        foreach (var c in s)
        {
            if (c is '\\' or ';' or ',' or ':' or '"') sb.Append('\\');
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>Contact cards escape \ ; , and new lines.</summary>
    public static string CardEscape(string s) =>
        s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n");

    private static void Line(StringBuilder sb, string key, string value)
    {
        if (value.Trim().Length > 0) sb.Append(key).Append(':').Append(CardEscape(value.Trim())).Append('\n');
    }

    /// <summary>Digits and a leading +; spaces, dots, dashes and brackets are dropped.</summary>
    public static string CleanNumber(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Trim())
        {
            if (char.IsDigit(c)) sb.Append(c);
            else if (c == '+' && sb.Length == 0) sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>Accepts "46.2044" and "46,2044".</summary>
    public static bool TryCoordinate(string s, double limit, out double value) =>
        double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && Math.Abs(value) <= limit;
}
