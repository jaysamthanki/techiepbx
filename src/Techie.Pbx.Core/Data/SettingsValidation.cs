using System.Net;
using System.Text.RegularExpressions;
using Techie.Pbx.Core.Ai;
using Techie.Pbx.Core.Models;
using Techie.Pbx.Core.Security;

namespace Techie.Pbx.Core.Data
{
    /// <summary>
    /// What a setting's value is allowed to be, per key. Pure functions over strings, so the
    /// settings page and <see cref="SettingsRepository"/> ask the same question the same way and
    /// nothing can be written that the loader would then quietly ignore.
    ///
    /// A blank value means "not set" everywhere in this system (AsteriskSettings reads it that
    /// way), so the per-key rules only apply to a value that has something in it: clearing a box
    /// is how an admin puts a setting back to its default, never a validation error.
    /// </summary>
    public static partial class SettingsValidation
    {
        /// <summary>Longer than any of these values has any business being.</summary>
        public const int MaxValueLength = 1024;

        /// <summary>
        /// The shortest provisioning password. It guards an endpoint a phone on any network can
        /// reach and it is typed once, into a DHCP option, so there is no reason for a short one
        /// (D77).
        /// </summary>
        public const int MinProvisioningPasswordLength = 8;

        /// <summary>
        /// The most parking slots there can be. A parked call is retrieved by dialling the slot
        /// number from any phone, so a slot number has to be one digit — which caps this at 9 and
        /// is what keeps slots clear of extensions, which are three digits or more (D119).
        /// </summary>
        public const int MaxParkingSlots = 9;

        /// <summary>
        /// The longest a call may sit parked. Ten minutes: longer than that and the caller has
        /// given up, and the call coming back to a phone nobody is at helps nobody.
        /// </summary>
        public const int MaxParkingTimeoutSeconds = 600;

        /// <summary>One slot is still parking. Fewer than one is switching it off, which is a setting of its own.</summary>
        public const int MinParkingSlots = 1;

        /// <summary>
        /// The shortest a call may sit parked. Half a minute is about as long as it takes to walk
        /// to the phone the call was parked for; anything shorter is a call that bounces back
        /// before anybody could have picked it up.
        /// </summary>
        public const int MinParkingTimeoutSeconds = 30;

        /// <summary>
        /// Every problem with this key and value; empty means it can be stored. Unknown keys are
        /// rejected here rather than only at the database, so the UI can say so too.
        /// </summary>
        public static List<string> Errors(string key, string? value)
        {
            var errors = new List<string>();

            if (!SettingsKeys.IsKnown(key))
                errors.Add($"'{key}' is not a known setting.");

            if (value == null)
            {
                errors.Add("Setting value is required.");
                return errors;
            }

            if (value.Length > MaxValueLength)
                errors.Add($"Setting value must be {MaxValueLength} characters or fewer.");

            var text = value.Trim();

            // Blank is how a setting goes back to its default, so there is nothing left to check.
            if (text.Length == 0)
                return errors;

            switch (key)
            {
                case SettingsKeys.AiOpenRouterApiKey:
                case SettingsKeys.AiElevenLabsApiKey:
                    if (!ApiKeyPattern().IsMatch(text))
                        errors.Add("An API key may only contain letters, digits, dots, dashes and underscores. Paste the key the provider issued, with no spaces or quotes around it.");
                    break;

                case SettingsKeys.AiOpenRouterModel:
                    if (!ModelPattern().IsMatch(text))
                        errors.Add("The model must be an OpenRouter model slug, e.g. openai/gpt-4o-mini.");
                    break;

                case SettingsKeys.AiOllamaModel:
                    if (!ModelPattern().IsMatch(text))
                        errors.Add("The model must be an Ollama model name, e.g. llama3.1:8b: letters, digits and . _ : / -, up to 128 characters.");
                    break;

                case SettingsKeys.AiOllamaUrl:
                    if (!IsOllamaUrl(text))
                        errors.Add("The Ollama URL must be an http or https address with a host and an optional port, e.g. http://10.8.20.5:11434, with no user name, password, query string or fragment.");
                    break;

                case SettingsKeys.AiProvider:
                    if (!AiModelProviders.IsKnown(text))
                        errors.Add($"The model provider must be one of: {string.Join(", ", AiModelProviders.All)}. Leave it blank for {AiModelProviders.Default}.");
                    break;

                case SettingsKeys.AiElevenLabsVoiceId:
                case SettingsKeys.AiElevenLabsModel:
                case SettingsKeys.AiSttModel:
                    if (!AiIdentifierPattern().IsMatch(text))
                        errors.Add("An ElevenLabs voice or model name may only contain letters, digits, dots, dashes and underscores.");
                    break;

                case SettingsKeys.AiLogTranscripts:
                case SettingsKeys.AiBargeIn:
                    if (!Toggles.IsKnown(text))
                        errors.Add($"Barge-in must be one of: {string.Join(", ", Toggles.All)}. Leave it blank for the default, which is on.");
                    break;

                case SettingsKeys.AiBargeInSensitivity:
                    if (!BargeInSensitivity.IsKnown(text))
                        errors.Add($"Barge-in sensitivity must be one of: {string.Join(", ", BargeInSensitivity.All)}. Leave it blank for {BargeInSensitivity.Default}.");
                    break;

                case SettingsKeys.AiMediaPort:
                    if (!int.TryParse(text, out var aiMediaPort) || aiMediaPort is < AiSettings.MinMediaPort or > 65535)
                        errors.Add($"The media port must be a whole number between {AiSettings.MinMediaPort} and 65535: below {AiSettings.MinMediaPort} a port needs privileges this application does not have.");
                    break;

                case SettingsKeys.AmiPort:
                    Port(errors, "AMI port", text);
                    break;

                case SettingsKeys.SipPort:
                    Port(errors, "SIP port", text);
                    break;

                case SettingsKeys.SipTcpPort:
                    Port(errors, "SIP TCP port", text);
                    break;

                case SettingsKeys.SipTlsPort:
                    Port(errors, "SIP TLS port", text);
                    break;

                case SettingsKeys.SipMaxContacts:
                    if (!int.TryParse(text, out var maxContacts) || maxContacts is < 1 or > 5)
                        errors.Add("Max contacts must be a whole number between 1 and 5.");
                    break;

                case SettingsKeys.SipStunServer:
                    if (!IsStunServer(text))
                        errors.Add("STUN server must be a hostname or IP address, optionally with :port, e.g. stun.l.google.com:19302.");
                    break;

                case SettingsKeys.SipCodecs:
                    Codecs(errors, text);
                    break;

                case SettingsKeys.AmiTimeoutSeconds:
                    if (!int.TryParse(text, out var timeout) || timeout is < 0 or > 600)
                        errors.Add("AMI timeout must be a whole number of seconds between 0 and 600 (0 waits forever).");
                    break;

                case SettingsKeys.AmiHost:
                    if (text.Any(char.IsWhiteSpace))
                        errors.Add("AMI host must be an IP address or a hostname, with no spaces in it.");
                    break;

                case SettingsKeys.SipBindAddress:
                    if (!IPAddress.TryParse(text, out _))
                        errors.Add("SIP bind address must be an IP address, e.g. 0.0.0.0 for every interface.");
                    break;

                case SettingsKeys.SipExternalAddress:
                    if (!IPAddress.TryParse(text, out _))
                        errors.Add("External address must be an IP address, e.g. 203.0.113.10.");
                    break;

                case SettingsKeys.SipLocalAddress:
                    if (!IPAddress.TryParse(text, out _))
                        errors.Add("Local address must be an IP address, e.g. 10.8.20.8.");
                    break;

                case SettingsKeys.SipLocalNets:
                    LocalNets(errors, text);
                    break;

                case SettingsKeys.AsteriskConfDirectory:
                    if (!text.StartsWith('/'))
                        errors.Add("The config directory must be an absolute path, e.g. /etc/asterisk.");
                    break;

                case SettingsKeys.AsteriskLogDirectory:
                    if (!text.StartsWith('/'))
                        errors.Add("The log directory must be an absolute path, e.g. /var/log/asterisk.");
                    break;

                case SettingsKeys.ProvisioningUsername:
                    if (!ProvisioningUsernamePattern().IsMatch(text))
                        errors.Add("Provisioning username must be 1 to 64 letters, digits, dots, dashes or underscores — it goes into the DHCP option 160 URL, where anything else would have to be escaped.");
                    break;

                case SettingsKeys.ProvisioningPassword:
                    if (!ProvisioningPasswordPattern().IsMatch(text))
                        errors.Add($"Provisioning password must be {MinProvisioningPasswordLength} to 64 letters, digits, dots, dashes, underscores or tildes — it goes into the DHCP option 160 URL, where a colon or an @ would split it.");
                    break;

                case SettingsKeys.ProvisioningAdminPassword:
                    if (!ProvisioningPasswordPattern().IsMatch(text))
                        errors.Add($"The Polycom web admin password must be {MinProvisioningPasswordLength} to 64 letters, digits, dots, dashes, underscores or tildes.");
                    break;

                case SettingsKeys.ProvisioningUserPassword:
                    if (!ProvisioningPasswordPattern().IsMatch(text))
                        errors.Add($"The Polycom web user password must be {MinProvisioningPasswordLength} to 64 letters, digits, dots, dashes, underscores or tildes.");
                    break;

                case SettingsKeys.CertAcmeServer:
                    if (!AcmeServers.IsKnown(text))
                        errors.Add($"The ACME server must be one of: {string.Join(", ", AcmeServers.All)}");
                    break;

                case SettingsKeys.CertAcmeAccountKeyPem:
                    if (!IsPrivateKeyPem(text))
                        errors.Add("The ACME account key must be a PEM private key. It is generated for you on the first order — there is normally no reason to type one in.");
                    break;

                case SettingsKeys.CertEmail:
                    if (!EmailPattern().IsMatch(text))
                        errors.Add("The certificate contact must be an email address, e.g. admin@example.com.");
                    break;

                case SettingsKeys.MailTransport:
                    if (!MailTransports.IsKnown(text))
                        errors.Add($"The mail transport must be one of: {string.Join(", ", MailTransports.All)}. Leave it blank to use Graph when this app has an Entra app credential, and send nothing when it has not.");
                    break;

                case SettingsKeys.MailFromAddress:
                    if (!EmailPattern().IsMatch(text))
                        errors.Add("The from address must be an email address, e.g. pbx@example.com. On Graph it must be a real mailbox in the tenant, because Graph sends as it.");
                    break;

                case SettingsKeys.MailFromName:
                    // It goes into a mail header, so the characters that would split one are out.
                    if (text.Any(c => c is '\r' or '\n' or '"' or '<' or '>'))
                        errors.Add("The from name goes into a mail header, so it cannot contain quotes, angle brackets or line breaks.");
                    break;

                case SettingsKeys.MailSmtpHost:
                    if (!HostPattern().IsMatch(text))
                        errors.Add("The SMTP host must be a hostname or IP address, e.g. smtp.sendgrid.net — no scheme and no port.");
                    break;

                case SettingsKeys.MailSmtpPort:
                    Port(errors, "SMTP port", text);
                    break;

                case SettingsKeys.MailSmtpUsername:
                    if (text.Any(c => c is '\r' or '\n'))
                        errors.Add("The SMTP username cannot contain line breaks.");
                    break;

                case SettingsKeys.MailSmtpPassword:
                    // No shape rule: it is whatever the relay issued — a SendGrid API key, a
                    // Google app password. Only the characters that would break the protocol.
                    if (text.Any(c => c is '\r' or '\n'))
                        errors.Add("The SMTP password cannot contain line breaks.");
                    break;

                case SettingsKeys.ParkingAudio:
                    if (!ParkingAudio.IsKnown(text))
                        errors.Add($"What a parked caller hears must be one of: {string.Join(", ", ParkingAudio.All)}. Leave it blank for the default, which is silence.");
                    break;

                case SettingsKeys.ParkingDtmfCode:
                    if (!IsParkingDtmfCode(text))
                        errors.Add("The park feature code must be a star and one or two digits, e.g. *3. It is pressed during a call, not dialled, so it cannot collide with an extension.");
                    break;

                case SettingsKeys.ParkingEnabled:
                    if (!Toggles.IsKnown(text))
                        errors.Add($"The parking setting must be one of: {string.Join(", ", Toggles.All)}. Leave it blank for the default, which is off.");
                    break;

                case SettingsKeys.ParkingMusicClass:
                    // The shape only: whether a class of that name exists is the Music on hold
                    // page's business, and a class an admin is about to create must not be
                    // unstorable here first (D122). A name Asterisk cannot match is still refused.
                    if (!MohClass.IsValidName(text))
                        errors.Add($"The music on hold class must be the name of a class on the Music on hold page: letters, digits, spaces, dashes and underscores, {MohClass.MaxNameLength} characters or fewer, and not 'default'. Leave it blank for the class that ships with the system.");
                    break;

                case SettingsKeys.ParkingSlots:
                    if (!int.TryParse(text, out var slots) || slots is < MinParkingSlots or > MaxParkingSlots)
                        errors.Add($"The number of parking slots must be a whole number between {MinParkingSlots} and {MaxParkingSlots}. A slot is retrieved by dialling its number, so there can only be as many as there are single digits.");
                    break;

                case SettingsKeys.ParkingTimeout:
                    if (!int.TryParse(text, out var parkingTimeout) || parkingTimeout is < MinParkingTimeoutSeconds or > MaxParkingTimeoutSeconds)
                        errors.Add($"The parking timeout must be a whole number of seconds between {MinParkingTimeoutSeconds} and {MaxParkingTimeoutSeconds}.");
                    break;

                case SettingsKeys.SystemNtpServer:
                    if (!HostPattern().IsMatch(text))
                        errors.Add("NTP server must be a hostname or IP address, e.g. pool.ntp.org.");
                    break;

                case SettingsKeys.SystemHostname:
                    if (text.Length != 0 && !HostPattern().IsMatch(text))
                        errors.Add("The hostname must be a bare hostname or IP address, e.g. pbx.example.com — no http:// and no path. Leave it empty to keep using whatever host the phone asked on.");
                    break;

                case SettingsKeys.SystemTimezone:
                    Timezone(errors, text);
                    break;

                case SettingsKeys.WebRequestLog:
                    if (!Toggles.IsKnown(text))
                        errors.Add($"The request log setting must be one of: {string.Join(", ", Toggles.All)}. Leave it blank for the default, which is on.");
                    break;
            }

            return errors;
        }

        /// <summary>
        /// A STUN server as rtp.conf takes it: a hostname or IP address, optionally with a port
        /// (D72). Public because the renderer's own settings object checks it the same way, so the
        /// value the page accepts and the value the file can carry are the same value.
        /// </summary>
        public static bool IsStunServer(string value)
        {
            var text = value.Trim();
            if (text.Length == 0 || text.Length > 255)
                return false;

            var separator = text.LastIndexOf(':');
            if (separator < 0)
                return HostPattern().IsMatch(text);

            var port = text[(separator + 1)..];

            return HostPattern().IsMatch(text[..separator]) &&
                int.TryParse(port, out var number) &&
                number is >= 1 and <= 65535;
        }

        /// <summary>
        /// The base URL of an Ollama-compatible server (D204): absolute, http or https, a host, an
        /// optional port and path, and nothing else — no user name or password, no query string, no
        /// fragment, no whitespace. A trailing slash is accepted because <see cref="Normalised"/>
        /// takes it off before the value is stored. The admin is pointing their own appliance at
        /// their own server, which is why an outbound URL is acceptable here at all (security.md).
        /// </summary>
        public static bool IsOllamaUrl(string value)
        {
            var text = value.Trim();

            if (text.Length == 0 || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) || text.IndexOfAny(['?', '#', '@', '\\']) >= 0)
                return false;

            return Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                uri.Host.Length > 0 &&
                uri.UserInfo.Length == 0 &&
                uri.Query.Length == 0 &&
                uri.Fragment.Length == 0;
        }

        /// <summary>
        /// The shape of the DTMF a user presses to park a call: a star and one or two digits
        /// (D119). Public because <c>ParkingSettings</c> checks it the same way before the value
        /// reaches features.conf, so the value the page accepts and the value the file can carry
        /// are the same value — the rule <see cref="IsZoneName"/> follows, for the same reason.
        /// </summary>
        public static bool IsParkingDtmfCode(string value) => ParkingDtmfPattern().IsMatch(value.Trim());

        /// <summary>
        /// Whether a value looks like a PEM private key, which is all that can honestly be checked
        /// without trying to use it: the ACME library is what decides whether the key is good, and
        /// it says so on the first order rather than here.
        /// </summary>
        public static bool IsPrivateKeyPem(string value)
        {
            var text = value.Trim();

            return text.StartsWith("-----BEGIN", StringComparison.Ordinal) &&
                text.Contains("PRIVATE KEY-----", StringComparison.Ordinal) &&
                text.EndsWith("-----", StringComparison.Ordinal);
        }

        /// <summary>
        /// The shape of an IANA zone name, which is <see cref="SystemTimezones.IsZoneName"/>: the
        /// check that keeps a stray character out of a conf file. Kept here because the renderer's
        /// settings object asks this question through this class, and one rule is what stops the
        /// two from drifting.
        /// </summary>
        public static bool IsZoneName(string value) => SystemTimezones.IsZoneName(value);

        /// <summary>
        /// The value as it is stored. <see cref="SettingsKeys.AiOllamaUrl"/> loses its surrounding
        /// whitespace and any trailing slash, so that the request path can be appended without
        /// doubling it (D204); every other key is stored exactly as given.
        /// </summary>
        public static string Normalised(string key, string value) =>
            key == SettingsKeys.AiOllamaUrl ? value.Trim().TrimEnd('/') : value;

        /// <summary>
        /// Whether this machine's zone database can be read at all. A machine without tzdata would
        /// otherwise reject every zone an admin chose, including the right one, so on such a
        /// machine the name is accepted on its shape alone.
        /// </summary>
        public static bool ZoneDatabaseIsReadable() => SystemTimezones.IsListed;

        /// <summary>
        /// Only codecs whose modules are on the modules.conf allowlist, because a codec Asterisk
        /// has no module for is a call that fails at answer time rather than a setting that is
        /// obviously wrong (D73).
        /// </summary>
        private static void Codecs(List<string> errors, string text)
        {
            var codecs = SipCodecs.Parse(text);

            if (codecs.Count == 0)
            {
                errors.Add($"Codecs must name at least one of: {string.Join(", ", SipCodecs.Allowed)}.");
                return;
            }

            foreach (var codec in codecs.Where(c => !SipCodecs.IsAllowed(c)))
                errors.Add($"'{codec}' is not a codec this system loads. Choose from: {string.Join(", ", SipCodecs.Allowed)}.");

            if (codecs.Count != codecs.Distinct(StringComparer.Ordinal).Count())
                errors.Add("Each codec may only be named once.");
        }

        /// <summary>
        /// The same rule PjsipTransport applies when it renders pjsip.conf: full CIDR form,
        /// network address and all. Checked here so a value that would fail the next apply
        /// cannot be stored in the first place.
        /// </summary>
        private static void LocalNets(List<string> errors, string text)
        {
            var entries = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (entries.Length == 0)
            {
                errors.Add("Local networks must be one or more comma separated CIDR ranges, e.g. 10.8.20.0/24.");
                return;
            }

            foreach (var entry in entries)
            {
                if (!IPNetwork.TryParse(entry, out _))
                    errors.Add($"Local network '{entry}' must be in CIDR form, e.g. 10.8.20.0/24.");
            }
        }

        private static void Port(List<string> errors, string what, string text)
        {
            if (!int.TryParse(text, out var port) || port is < 1 or > 65535)
                errors.Add($"{what} must be a whole number between 1 and 65535.");
        }

        /// <summary>
        /// The zone is chosen from a list now rather than typed (D75), so the rule is membership of
        /// that list: it is the zone name that goes into every GotoIfTime a time condition writes,
        /// and a name Asterisk cannot resolve would make the rule never match (D74). The shape check
        /// comes first so that a value which arrived some other way is reported as the wrong kind of
        /// thing rather than as a zone this server happens not to have.
        /// </summary>
        private static void Timezone(List<string> errors, string text)
        {
            if (!IsZoneName(text))
            {
                errors.Add($"'{text}' is not an IANA zone name. Choose one from the list, e.g. Europe/London.");
                return;
            }

            // The system's own zone database is the list, rather than one of ours to keep current.
            if (!SystemTimezones.IsKnown(text) && SystemTimezones.IsListed)
                errors.Add($"This server has no timezone called '{text}'. Choose one from the list, e.g. Europe/London.");
        }

        /// <summary>
        /// An email address, checked loosely on purpose: the only thing this address is used for is
        /// the ACME account's expiry warnings, and a rule strict enough to be interesting would
        /// reject somebody's real address.
        /// </summary>
        [GeneratedRegex(@"^[^@\s]+@[A-Za-z0-9]([A-Za-z0-9.\-]{0,253}[A-Za-z0-9])?\z")]
        private static partial Regex EmailPattern();

        /// <summary>A hostname or IP address, the same shape a trunk's server host has to be.</summary>
        [GeneratedRegex(@"^[A-Za-z0-9]([A-Za-z0-9.\-]{0,253}[A-Za-z0-9])?\z")]
        private static partial Regex HostPattern();

        /// <summary>
        /// A star and one or two digits: the whole vocabulary a mid-call feature code has, and
        /// narrow enough that nothing here could ever break out of a features.conf line (D119).
        /// </summary>
        [GeneratedRegex(@"^\*[0-9]{1,2}\z")]
        private static partial Regex ParkingDtmfPattern();

        /// <summary>
        /// URL-safe characters only, because <see cref="SettingsKeys.ProvisioningPassword"/> ends
        /// up inside a URL (D77). Reused for the two Polycom device account passwords too: they
        /// are written into an XML attribute rather than a URL, but the same narrow charset also
        /// keeps them clear of every character the conf renderers' own safety check refuses (D84).
        /// The lower bound is <see cref="MinProvisioningPasswordLength"/>, written out here because
        /// an attribute needs a literal.
        /// </summary>
        [GeneratedRegex(@"^[A-Za-z0-9._~\-]{8,64}\z")]
        private static partial Regex ProvisioningPasswordPattern();

        [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,64}\z")]
        private static partial Regex ProvisioningUsernamePattern();

        /// <summary>
        /// A provider API key, checked for shape only: every vendor issues its own spelling and
        /// they all change over time, so the rule is the narrow-but-neutral one — the characters a
        /// header value can carry without quoting, and nothing else, which is also what keeps a
        /// pasted key from dragging a newline into an HTTP request (F11, D198).
        /// </summary>
        [GeneratedRegex(@"^[A-Za-z0-9._\-]{8,200}\z")]
        private static partial Regex ApiKeyPattern();

        /// <summary>An OpenRouter model slug: <c>vendor/model</c>, with the punctuation those slugs actually use.</summary>
        [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._:\-/]{0,127}\z")]
        private static partial Regex ModelPattern();

        /// <summary>An ElevenLabs voice or model name — dots, dashes and underscores, no spaces (F11, D198).</summary>
        [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,64}\z")]
        private static partial Regex AiIdentifierPattern();
    }
}
