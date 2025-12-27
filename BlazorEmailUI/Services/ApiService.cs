using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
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

        private async Task<string?> GetAuthTokenAsync()
        {
            try
            {
                var token = await _localStorage.GetItemAsync<string>("authToken");
                Console.WriteLine($"[ApiService] Token retrieved: {(string.IsNullOrEmpty(token) ? "NO TOKEN" : "Token found (length: " + token.Length + ")")}");
                return token;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ApiService] Error getting token: {ex.Message}");
                return null;
            }
        }

        public async Task<T?> GetAsync<T>(string endpoint)
        {
            var token = await GetAuthTokenAsync();
            var fullUrl = _httpClient.BaseAddress != null 
                ? new Uri(_httpClient.BaseAddress, endpoint).ToString() 
                : endpoint;
            Console.WriteLine($"[ApiService] GET from: {fullUrl}");
            
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                Console.WriteLine($"[ApiService] Authorization header set");
            }
            else
            {
                Console.WriteLine($"[ApiService] WARNING: No authorization token available!");
            }
            
            var response = await _httpClient.SendAsync(request);
            Console.WriteLine($"[ApiService] Response status: {response.StatusCode}");
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"[ApiService] Error response: {errorContent}");
            }
            
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>();
        }

        public async Task<TResponse?> PostAsync<TRequest, TResponse>(string endpoint, TRequest data)
        {
            var token = await GetAuthTokenAsync();
            var fullUrl = _httpClient.BaseAddress != null 
                ? new Uri(_httpClient.BaseAddress, endpoint).ToString() 
                : endpoint;
            Console.WriteLine($"[ApiService] POST to: {fullUrl}");
            
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");
            
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                Console.WriteLine($"[ApiService] Authorization header set");
            }
            
            var response = await _httpClient.SendAsync(request);
            Console.WriteLine($"[ApiService] Response status: {response.StatusCode}");
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"[ApiService] Error response: {errorContent}");
            }
            
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<TResponse>();
        }

        public async Task PostAsync<TRequest>(string endpoint, TRequest data)
        {
            var token = await GetAuthTokenAsync();
            
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");
            
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }

        public async Task<byte[]> GetBytesAsync(string endpoint)
        {
            var token = await GetAuthTokenAsync();
            
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync();
        }

        public async Task PutAsync<TRequest>(string endpoint, TRequest data)
        {
            var token = await GetAuthTokenAsync();
            
            using var request = new HttpRequestMessage(HttpMethod.Put, endpoint);
            request.Content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");
            
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }

        public async Task<TResponse?> PostAsync<TResponse>(string endpoint, object data)
        {
            var token = await GetAuthTokenAsync();
            
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");
            
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<TResponse>();
        }

        public async Task DeleteAsync(string endpoint)
        {
            var token = await GetAuthTokenAsync();
            
            using var request = new HttpRequestMessage(HttpMethod.Delete, endpoint);
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }

        // Disposition Methods
        public async Task<List<DispositionDto>?> GetDispositionsAsync()
        {
            return await GetAsync<List<DispositionDto>>("Dispositions");
        }

        public async Task<List<SubDispositionDto>?> GetSubDispositionsAsync(int dispositionId)
        {
            return await GetAsync<List<SubDispositionDto>>($"Dispositions/{dispositionId}/subdispositions");
        }

        public async Task CreateDispositionAsync(DispositionDto dto)
        {
            await PostAsync("Dispositions", dto);
        }

        public async Task UpdateDispositionAsync(DispositionDto dto)
        {
            await PutAsync($"Dispositions/{dto.Id}", dto);
        }

        public async Task DeleteDispositionAsync(int id)
                {
            await DeleteAsync($"Dispositions/{id}");
        }

        public async Task CreateSubDispositionAsync(SubDispositionDto dto)
        {
            await PostAsync("Dispositions/subdispositions", dto);
        }

        public async Task UpdateSubDispositionAsync(SubDispositionDto dto)
        {
            await PutAsync($"Dispositions/subdispositions/{dto.Id}", dto);
        }

        public async Task DeleteSubDispositionAsync(int id)
        {
            await DeleteAsync($"Dispositions/subdispositions/{id}");
        }

        // Helper methods for attachment download
        public async Task<string?> GetTokenAsync()
        {
            try
            {
                return await _localStorage.GetItemAsync<string>("authToken");
            }
            catch
            {
                return null;
            }
        }

        public string GetBaseUrl()
        {
            return _httpClient.BaseAddress?.ToString().TrimEnd('/') ?? "";
        }
    }
}
