using System.Text.Json.Nodes;
using SignDocsBrasil.OutSystems.Structures;

namespace SignDocsBrasil.OutSystems.Internal
{
    internal static class Text
    {
        internal static string Or(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

        /// <summary>Encodes a path segment (ids come from the app; never trust them in a URL).</summary>
        internal static string Seg(string value) => Uri.EscapeDataString(value.Trim());

        /// <summary>Caller's key, or a fresh UUID so internal retries never duplicate a create.</summary>
        internal static string IdempotencyKey(string? key) => string.IsNullOrWhiteSpace(key) ? Guid.NewGuid().ToString() : key.Trim();

        /// <summary>The link delivered to the signer: {url}?cs={url-encoded clientSecret}.</summary>
        internal static string SignerLink(string url, string clientSecret)
        {
            if (url.Length == 0 || clientSecret.Length == 0) return string.Empty;
            var sep = url.Contains('?') ? "&" : "?";
            return url + sep + "cs=" + Uri.EscapeDataString(clientSecret);
        }

        internal static string SafeFileName(string value)
        {
            var chars = value.Trim().Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray();
            return chars.Length == 0 ? "documento" : new string(chars);
        }

        internal static string FileNameFromUrl(string url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                var last = Uri.UnescapeDataString(uri.Segments.LastOrDefault() ?? string.Empty).Trim('/');
                if (last.Length > 0) return last;
            }
            return "documento-assinado.pdf";
        }
    }

    internal static class Validate
    {
        internal static string? Required(string? value, string name) => string.IsNullOrWhiteSpace(value) ? $"{name} is required." : null;

        internal static string? Signer(Signer s)
        {
            if (string.IsNullOrWhiteSpace(s.Name)) return "Signer.Name is required.";
            if (string.IsNullOrWhiteSpace(s.UserExternalId)) return "Signer.UserExternalId is required.";
            var cpf = Digits(s.Cpf);
            var cnpj = Digits(s.Cnpj);
            if (cpf.Length == 0 && cnpj.Length == 0) return "Signer.Cpf or Signer.Cnpj is required.";
            if (cpf.Length > 0 && cpf.Length != 11) return "Signer.Cpf must have 11 digits.";
            if (cnpj.Length > 0 && cnpj.Length != 14) return "Signer.Cnpj must have 14 digits.";
            return null;
        }

        /// <summary>Strips punctuation (123.456.789-09 -> 12345678909). The API wants digits only.</summary>
        internal static string Digits(string? value) => new string((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
    }

    internal static class Payload
    {
        internal static JsonObject Signer(Signer s)
        {
            var o = new JsonObject
            {
                ["name"] = s.Name.Trim(),
                ["userExternalId"] = s.UserExternalId.Trim(),
            };
            var cpf = Validate.Digits(s.Cpf);
            var cnpj = Validate.Digits(s.Cnpj);
            if (cpf.Length > 0) o["cpf"] = cpf;
            if (cnpj.Length > 0) o["cnpj"] = cnpj;
            AddText(o, "email", s.Email);
            AddText(o, "phone", s.Phone);
            AddText(o, "otpChannel", s.OtpChannel);
            return o;
        }

        internal static void AddDocument(JsonObject body, byte[]? content, string? filename)
        {
            if (content == null || content.Length == 0) return;
            var doc = new JsonObject { ["content"] = Convert.ToBase64String(content) };
            AddText(doc, "filename", filename);
            body["document"] = doc;
        }

        /// <summary>Owner is sent only with an e-mail: owner set + different signer e-mail = invite e-mail.</summary>
        internal static void AddOwner(JsonObject body, string? name, string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return;
            var owner = new JsonObject { ["email"] = email.Trim() };
            AddText(owner, "name", name);
            body["owner"] = owner;
        }

        internal static void AddText(JsonObject o, string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) o[name] = value.Trim();
        }

        internal static void AddList(JsonObject o, string name, IEnumerable<string>? values)
        {
            if (values == null) return;
            var arr = new JsonArray();
            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v)) arr.Add(v.Trim().ToLowerInvariant());
            }
            if (arr.Count > 0) o[name] = arr;
        }

        internal static void AddMetadata(JsonObject o, IEnumerable<MetadataEntry>? entries)
        {
            if (entries == null) return;
            var md = new JsonObject();
            foreach (var e in entries)
            {
                if (!string.IsNullOrWhiteSpace(e.Key)) md[e.Key.Trim()] = e.Value ?? string.Empty;
            }
            if (md.Count > 0) o["metadata"] = md;
        }
    }
}
