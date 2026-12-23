using System.Net;
using System.Text.Json;


namespace WatchingCache;

    public class RootObject
    {
        public Event_properties event_properties { get; set; }
    }

    public class Event_properties
    {
        public string[] avatarIdsEncountered { get; set; }
    }

    internal static class Program
    {
        static string authcookie = string.Empty;
        private static bool isLinux = false;
        static string tempRoot;
        static string _directoryPath; //needs linux check
        static FileSystemWatcher _watcher;
        static VRChatAPIModel _apiModel = new();
        static DatabaseAPI _databaseApi = new();
        static void Main()
        {
            if (OperatingSystem.IsLinux()) isLinux = true; else if (OperatingSystem.IsWindows()) isLinux = false; //linux check
            Console.WriteLine("Welcome to Cache Watcher!");
            HandleAuthCookie();
            if (isLinux)
            {
                tempRoot = @"Steam/steamapps/compatdata/438100/pfx/drive_c/users/steamuser/AppData/Local/Temp/VRChat/VRChat/"; //should be a arg for different distro, also do different distros even work?
                _directoryPath = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), tempRoot));
            }
            else
            {
                tempRoot = @"VRChat\VRChat";
                _directoryPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), tempRoot));
            }

            _watcher = new(_directoryPath);
            Console.WriteLine(_directoryPath);
            Task.Run(WatchForFileChanges);
            Console.ReadKey();
        }

        static void HandleAuthCookie()
        {
            if (File.Exists(".\\data")) authcookie = File.ReadAllText(".\\data");
            _apiModel.SetAuthCookie(authcookie);
            var authResponse = _apiModel.VerifyAuthCookie();
            if (authResponse.statusCode is not HttpStatusCode.OK)
            {
                Console.WriteLine("authResponse.statusCode is not HttpStatusCode.OK");
                HandleLogin();
                if (_apiModel.TryGetAuthCookie(out var authCookie)) File.WriteAllText(".\\data", authCookie); Console.WriteLine(authCookie);
                return;
            }

            var twofactor = _apiModel.CheckFor2FA();
            if (twofactor.statusCode is HttpStatusCode.OK)
            {
                Console.WriteLine("twofactor.statusCode is HttpStatusCode.OK");
                HandleTwoFactorAuth();
            }
            else if (twofactor.statusCode is HttpStatusCode.Unauthorized)
            {
                Console.WriteLine("twofactor.statusCode is HttpStatusCode.Unauthorized");
                HandleLogin();
            }
            
        }

        static void HandleLogin()
        {
            bool isLoggedIn = false;
            while (!isLoggedIn)
            {
                Console.Write("Please enter your username or email: ");
                var username = Console.ReadLine();
                Console.WriteLine();
                Console.Write("Please enter your password: ");
                var password = Console.ReadLine();
                var loginResponse = _apiModel.Login(username, password);
                switch (loginResponse.statusCode)
                {
                    case HttpStatusCode.OK:
                        Console.WriteLine("Login Successful");
                        isLoggedIn = true;
                        if (_apiModel.TryGetAuthCookie(out var authCookie)) File.WriteAllText(".\\data", authCookie); Console.WriteLine(authCookie);
                        break;
                    case HttpStatusCode.BadRequest:
                        Console.WriteLine("Username/Email and/or password cannot be empty");
                        break;
                    case HttpStatusCode.Unauthorized:
                        Console.WriteLine("Invalid username or password");
                        break;
                    case HttpStatusCode.Continue:
                        Console.WriteLine("Need 2FA code");
                        HandleTwoFactorAuth();
                        continue;
                }
            }
        }

        static void HandleTwoFactorAuth()
        {
            bool isVaild2FA = false;
            while (!isVaild2FA)
            {
                Console.Write("Please enter 2FA code: ");
                var twofactor = Console.ReadLine();
                var twofactorResponse = _apiModel.Verify2FA(twofactor);
                switch (twofactorResponse.statusCode)
                {
                    case HttpStatusCode.OK:
                        Console.WriteLine("2FA code verified");
                        isVaild2FA = true;
                        if (_apiModel.TryGetAuthCookie(out var authCookie)) File.WriteAllText(".\\data", authCookie); Console.WriteLine(authCookie);
                        break;
                    case HttpStatusCode.BadRequest:
                        Console.WriteLine("Invalid 2FA code");
                        break;
                    case HttpStatusCode.Unauthorized:
                        Console.WriteLine("Invalid Auth cookie");
                        HandleAuthCookie();
                        continue;
                }
            }
        }

        static void WatchForFileChanges()
        {
            Console.WriteLine("Started Watcher");
            _watcher.EnableRaisingEvents = true;
            _watcher.IncludeSubdirectories = true;
            _watcher.Changed += OnFileEdited;
            while (true) if (Console.KeyAvailable) if (Console.ReadKey(true).Key == ConsoleKey.Enter) return;
        }
        static void OnFileEdited(object sender, FileSystemEventArgs e) 
        {
            
            if (e.Name != null && e.Name == "amplitude.cache")
            {
                ParseAmplitudeCache(e.FullPath);
            }
        }

        static async void ParseAmplitudeCache(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                List<RootObject> data = null;
                try
                {
                    data = JsonSerializer.Deserialize<List<RootObject>>(fs);
                }
                catch (Exception e)
                {
                    Console.WriteLine(e);
                }
                

                if (data != null && data.Count > 0 && data[0].event_properties.avatarIdsEncountered != null)
                {
                    foreach (var id in data[0].event_properties.avatarIdsEncountered)
                    {
                        if (_databaseApi.VerifyAvatarID(id).statusCode is HttpStatusCode.Found) { Console.WriteLine($"{id} already in database");  continue; }
                        JsonDocument avatarData;
                        var avatarResponse = _apiModel.GetAvatarJSON(id, out avatarData);
                        switch (avatarResponse.statusCode)
                        {
                            case HttpStatusCode.OK:
                            {
                                _databaseApi.InsertAvatar(avatarData);
                                Console.WriteLine($"logged {id}");
                                break;
                            }
                            case HttpStatusCode.Unauthorized:
                                Console.WriteLine(avatarResponse.message);
                                break;
                            case HttpStatusCode.NotFound:
                                Console.WriteLine($"{id} private or deleted");
                                break;
                        }
                        
                    }
                }
            }
        }
    }
