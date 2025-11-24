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
            try
            {
                var request = new LoginRequest { Username = username, Password = password };
                var response = await _apiService.PostAsync<LoginRequest, LoginResponse>("/api/Auth/login", request);

                if (response != null && !string.IsNullOrEmpty(response.Token))
                {
                    await _localStorage.SetItemAsync("authToken", response.Token);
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
            catch
            {
                return false;
            }
        }

        public async Task LogoutAsync()
        {
            await _localStorage.RemoveItemAsync("authToken");
            await _localStorage.RemoveItemAsync("currentUser");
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

        private void NotifyAuthStateChanged() => OnAuthStateChanged?.Invoke();
    }
}
