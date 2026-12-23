//Credit to Nick (IsThatTheRealNick), thank you for the slinky
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WatchingCache;

internal partial class VRChatAPIModel
{
    internal readonly struct APIResponse
    {
        internal HttpStatusCode statusCode { get; init; }
        internal string message { get; init; }
    }
    
    private const string FIREFOX_USER_AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:140.0) Gecko/20100101 Firefox/140.";
    
    private const string DOMAIN = "api.vrchat.cloud";
    private const string AUTH_ENDPOINT = $"https://{DOMAIN}/api/1/auth";
    private const string AVATAR_ENDPOINT = $"https://{DOMAIN}/api/1/avatars";

    [GeneratedRegex("avtr_[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}")]
    internal static partial Regex AvatarRegex();
    
    private readonly HttpClient httpClient;
    private readonly CookieContainer cookieContainer;

    internal VRChatAPIModel()
    {
        httpClient = new HttpClient(new SocketsHttpHandler { UseCookies = true , CookieContainer = cookieContainer = new CookieContainer() });
        httpClient.DefaultRequestHeaders.Add("user-agent", FIREFOX_USER_AGENT);
    }

    internal void SetAuthCookie(string authCookie)
    {
        if (!string.IsNullOrEmpty(authCookie))
            cookieContainer.Add(new Cookie("auth", authCookie, null, DOMAIN));
    }
    
    internal APIResponse VerifyAuthCookie()
    {
        if (TryGetAuthCookie(out var authCookie) && string.IsNullOrEmpty(authCookie))
            return new APIResponse { statusCode = HttpStatusCode.Unauthorized, message = "Missing Credentials" };
            
        var response = httpClient.GetAsync(AUTH_ENDPOINT).ConfigureAwait(false).GetAwaiter().GetResult();

        if (!response.IsSuccessStatusCode)
            return new APIResponse { statusCode = HttpStatusCode.Unauthorized, message = "Missing Credentials" };
        
        var content = response.Content.ReadAsStringAsync().ConfigureAwait(false).GetAwaiter().GetResult();
        var jsonNode = JsonNode.Parse(content);
        
        return jsonNode["ok"]?.GetValue<bool>() == true
            ? new APIResponse { statusCode = HttpStatusCode.OK }
            : new APIResponse { statusCode = HttpStatusCode.Gone, message = "Auth Cookie Expired" };
    }

    internal APIResponse CheckFor2FA()
    {
        var response = httpClient.GetAsync($"{AUTH_ENDPOINT}/user").ConfigureAwait(false).GetAwaiter().GetResult();

        if (!response.IsSuccessStatusCode)
            return new APIResponse { statusCode = HttpStatusCode.Unauthorized, message = "Invalid Username/Password" };
        
        var content = response.Content.ReadAsStringAsync().ConfigureAwait(false).GetAwaiter().GetResult();
        var jsonNode = JsonNode.Parse(content);

        return jsonNode["requiresTwoFactorAuth"] != null
            ? new APIResponse { statusCode = HttpStatusCode.OK, message = "Has 2FA." }
            : new APIResponse { statusCode = HttpStatusCode.NoContent };
    }
    
    internal APIResponse Login(string usernameOrEmail, string password)
    {
        var isMissingUsernameOrEmail = string.IsNullOrEmpty(usernameOrEmail);
        var isMissingPassword = string.IsNullOrEmpty(password);
        
        switch (isMissingUsernameOrEmail)
        {
            case true when isMissingPassword:
                return new APIResponse { statusCode = HttpStatusCode.BadRequest, message = "Username/Email & Password Cannot Be Empty"};
            case true:
                return new APIResponse { statusCode = HttpStatusCode.BadRequest, message = "Username/Email Cannot Be Empty"};
        }

        if (isMissingPassword)
            return new APIResponse { statusCode = HttpStatusCode.BadRequest, message = "Password Cannot Be Empty"};
        
        var encodedAuthorization = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Uri.EscapeDataString(usernameOrEmail)}:{Uri.EscapeDataString(password)}"));

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", encodedAuthorization);
        
        var response = httpClient.GetAsync($"{AUTH_ENDPOINT}/user").ConfigureAwait(false).GetAwaiter().GetResult();

        if (!response.IsSuccessStatusCode)
            return new APIResponse { statusCode = HttpStatusCode.Unauthorized, message = "Invalid Username/Password" };
        
        var content = response.Content.ReadAsStringAsync().ConfigureAwait(false).GetAwaiter().GetResult();
        var jsonNode = JsonNode.Parse(content);
        
        return jsonNode["requiresTwoFactorAuth"] != null
            ? new APIResponse { statusCode = HttpStatusCode.Continue, message = "Requires 2FA" } 
            : new APIResponse { statusCode = HttpStatusCode.OK };
    }

    internal APIResponse Verify2FA(string code)
    {
        var response = httpClient.PostAsync($"{AUTH_ENDPOINT}/twofactorauth/totp/verify", new StringContent($$"""
            {
              "code": "{{code}}"
            }
            """, Encoding.UTF8, "application/json")).ConfigureAwait(false).GetAwaiter().GetResult();

        if (response.StatusCode is HttpStatusCode.Unauthorized)
            return new APIResponse { statusCode = HttpStatusCode.Unauthorized, message = "Missing Credentials" };
        
        var content = response.Content.ReadAsStringAsync().ConfigureAwait(false).GetAwaiter().GetResult();
        var jsonNode = JsonNode.Parse(content);

        return jsonNode["verified"]?.GetValue<bool>() == true
            ? new APIResponse { statusCode = HttpStatusCode.OK }
            : new APIResponse { statusCode = HttpStatusCode.BadRequest, message = "Invalid 2FA Code"};
    }

    internal APIResponse GetAvatarJSON(string avatarID, out JsonDocument avatarJSON)
    {
        avatarJSON = null;
        
        var response = httpClient.GetAsync($"{AVATAR_ENDPOINT}/{avatarID}").ConfigureAwait(false).GetAwaiter().GetResult();

        switch (response.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                return new APIResponse { statusCode = HttpStatusCode.Unauthorized, message = "Missing Credentials" };
            case HttpStatusCode.NotFound:
                return new APIResponse { statusCode = HttpStatusCode.NotFound, message = "Avatar doesn't exist!" };
        }
        
        var content = response.Content.ReadAsStringAsync().ConfigureAwait(false).GetAwaiter().GetResult();
        avatarJSON = JsonDocument.Parse(content);

        return new APIResponse { statusCode = HttpStatusCode.OK };
    }
    
    internal bool TryGetAuthCookie(out string authCookie)
    {
        foreach (Cookie cookie in cookieContainer.GetAllCookies())
        {
            if (cookie.Name is not "auth")
                continue;
            
            authCookie = cookie.Value;
            return true;
        }

        authCookie = null;
        return false;
    }

    internal APIResponse SwitchToAvatar(string avatarID)
    {
        var response = httpClient.PutAsync($"{AVATAR_ENDPOINT}/{avatarID}/select", null).ConfigureAwait(false).GetAwaiter().GetResult();

        return !response.IsSuccessStatusCode ? new APIResponse { statusCode = HttpStatusCode.Unauthorized, message = "Invalid Username/Password" }
            : new APIResponse { statusCode = HttpStatusCode.OK };
    }
}
