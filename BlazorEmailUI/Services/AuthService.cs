using Blazored.LocalStorage;
using BlazorEmailUI.Models;
using Microsoft.AspNetCore.Components;

namespace BlazorEmailUI.Services
{
    public class AuthService
    {
        private readonly ApiService _apiService;
        private readonly ILocalStorageService _localStorage;
        private readonly NavigationManager _navigationManager;

        public UserInfo? CurrentUser { get; private set; }
        public event Action? OnAuthStateChanged;

        public AuthService(ApiService apiService, ILocalStorageService localStorage, NavigationManager navigationManager)
        {
            _apiService = apiService;
            _localStorage = localStorage;
            _navigationManager = navigationManager;
        }

        public async Task<bool> LoginAsync(string username, string password)
        {
            var request = new LoginRequest { Username = username, Password = password };
            var response = await _apiService.PostAsync<LoginRequest, LoginResponse>("Auth/login", request);

            if (response != null && !string.IsNullOrEmpty(response.Token))
            {
                await _localStorage.SetItemAsync("authToken", response.Token);
                await _localStorage.SetItemAsync("userName", response.FullName ?? response.Username ?? username);
                await _localStorage.SetItemAsync("userRole", response.Role ?? "Agent");
                CurrentUser = new UserInfo
                {
                    Username = response.Username,
                    FullName = response.FullName,
                    Role = response.Role,
                    Email = response.Email,
                    Token = response.Token
                };
                await _localStorage.SetItemAsync("currentUser", CurrentUser);
                NotifyAuthStateChanged();
                return true;
            }
            return false;
        }

        public async Task LogoutAsync()
        {
            await _localStorage.RemoveItemAsync("authToken");
            await _localStorage.RemoveItemAsync("currentUser");
            await _localStorage.RemoveItemAsync("userName");
            await _localStorage.RemoveItemAsync("userRole");
            CurrentUser = null;
            NotifyAuthStateChanged();
            _navigationManager.NavigateTo("/login");
        }

        public async Task InitializeAsync()
        {
            var user = await _localStorage.GetItemAsync<UserInfo>("currentUser");
            if (user != null)
            {
                CurrentUser = user;
                NotifyAuthStateChanged();
            }
        }

        public bool IsAuthenticated() => CurrentUser != null;

        public bool IsManager() => CurrentUser?.Role == "Manager";

        public string GetUserRole() => CurrentUser?.Role ?? "Agent";

        private void NotifyAuthStateChanged() => OnAuthStateChanged?.Invoke();
    }
}
