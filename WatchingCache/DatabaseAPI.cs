using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WatchingCache;

internal partial class DatabaseAPI
{
    internal readonly struct APIResponse
    {
        internal HttpStatusCode statusCode { get; init; }
        internal string message { get; init; }
    }
    
    //private const string FIREFOX_USER_AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:140.0) Gecko/20100101 Firefox/140.";
    
    private const string DOMAIN = "127.0.0.1:5266";
    private const string AVATAR_ENDPOINT = $"http://{DOMAIN}/db/avatar";
    //private const string SEARCH_ENDPOINT = $"http://{DOMAIN}/search/vrcx";
    
    private readonly HttpClient httpClient;
    
    internal DatabaseAPI()
    {
        httpClient = new HttpClient();
    }
    
    internal APIResponse VerifyAvatarID(string avatarID)
    {
        var response = httpClient.GetAsync($"{AVATAR_ENDPOINT}/id?id={avatarID}").ConfigureAwait(false).GetAwaiter().GetResult();

        switch (response.StatusCode)
        {
            case HttpStatusCode.Found:
                return new APIResponse { statusCode = HttpStatusCode.Found, message = "Avatar found in database" };
            case HttpStatusCode.NotFound:
                return new APIResponse { statusCode = HttpStatusCode.NotFound, message = "Avatar not found in database" };
            case HttpStatusCode.BadRequest:
                return new APIResponse { statusCode = HttpStatusCode.BadRequest, message = "Invalid avatar format" };
            default:
                return new APIResponse { statusCode = HttpStatusCode.InternalServerError, message = "Error searching database"};
        }
    }
    
    internal APIResponse InsertAvatar(JsonDocument avatarJSON)
    {
        
        var response = httpClient.PostAsync($"{AVATAR_ENDPOINT}/", JsonContent.Create(avatarJSON)).ConfigureAwait(false).GetAwaiter().GetResult();

        switch (response.StatusCode)
        {
            case HttpStatusCode.Found:
                return new APIResponse { statusCode = HttpStatusCode.Found, message = "Avatar found in database" };
            case HttpStatusCode.Created:
                return new APIResponse { statusCode = HttpStatusCode.Created, message = "Avatar created in database" };
            default:
                return new APIResponse { statusCode = HttpStatusCode.InternalServerError, message = "Error adding to database" };
        }
    }
}