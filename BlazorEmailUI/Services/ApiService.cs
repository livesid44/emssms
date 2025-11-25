using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BlazorEmailUI.Models;
using Blazored.LocalStorage;

namespace BlazorEmailUI.Services
{
    public class ApiService
    {
        private readonly HttpClient _httpClient;
        private readonly ILocalStorageService _localStorage;
        private readonly IConfiguration _configuration;

        public ApiService(HttpClient httpClient, ILocalStorageService localStorage, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _localStorage = localStorage;
            _configuration = configuration;
        }

        private async Task<HttpClient> GetAuthenticatedClient()
        {
            var token = await _localStorage.GetItemAsync<string>("authToken");
            if (!string.IsNullOrEmpty(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("******", token);
            }
            return _httpClient;
        }

        public async Task<T?> GetAsync<T>(string endpoint)
        {
            var client = await GetAuthenticatedClient();
            var fullUrl = client.BaseAddress != null 
                ? new Uri(client.BaseAddress, endpoint).ToString() 
                : endpoint;
            Console.WriteLine($"[ApiService] GET from: {fullUrl}");
            var response = await client.GetAsync(endpoint);
            Console.WriteLine($"[ApiService] Response status: {response.StatusCode}");
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>();
        }

        public async Task<TResponse?> PostAsync<TRequest, TResponse>(string endpoint, TRequest data)
        {
            var client = await GetAuthenticatedClient();
            var fullUrl = client.BaseAddress != null 
                ? new Uri(client.BaseAddress, endpoint).ToString() 
                : endpoint;
            Console.WriteLine($"[ApiService] POST to: {fullUrl}");
            var response = await client.PostAsJsonAsync(endpoint, data);
            Console.WriteLine($"[ApiService] Response status: {response.StatusCode}");
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<TResponse>();
        }

        public async Task PostAsync<TRequest>(string endpoint, TRequest data)
        {
            var client = await GetAuthenticatedClient();
            var response = await client.PostAsJsonAsync(endpoint, data);
            response.EnsureSuccessStatusCode();
        }

        public async Task<byte[]> GetBytesAsync(string endpoint)
        {
            var client = await GetAuthenticatedClient();
            var response = await client.GetAsync(endpoint);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync();
        }
    }
}
