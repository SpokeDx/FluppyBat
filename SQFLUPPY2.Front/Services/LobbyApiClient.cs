using System.Net.Http.Json;
using SQFLUPPY2.Front.Models;

namespace SQFLUPPY2.Front.Services;

/// <summary>
/// Клиентский сервис для вызова всех CRUD-методов LobbiesController из Blazor.
/// </summary>
public sealed class LobbyApiClient(HttpClient http)
{
    public async Task<List<LobbyDto>> GetAllAsync() =>
        await http.GetFromJsonAsync<List<LobbyDto>>("api/lobbies") ?? [];

    public async Task<LobbyDto?> GetByCodeAsync(string code)
    {
        var response = await http.GetAsync($"api/lobbies/{Uri.EscapeDataString(code)}");
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<LobbyDto>()
            : null;
    }

    public async Task<LobbyDto?> GetByNameAsync(string name)
    {
        var response = await http.GetAsync($"api/lobbies/by-name/{Uri.EscapeDataString(name)}");
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<LobbyDto>()
            : null;
    }

    public async Task<LobbyDto?> CreateAsync(CreateLobbyForm form)
    {
        var response = await http.PostAsJsonAsync("api/lobbies", form);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<LobbyDto>()
            : null;
    }

    public async Task<LobbyDto?> UpdateAsync(string code, UpdateLobbyForm form)
    {
        var response = await http.PutAsJsonAsync($"api/lobbies/{Uri.EscapeDataString(code)}", form);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<LobbyDto>()
            : null;
    }

    public async Task<bool> DeleteAsync(string code)
    {
        var response = await http.DeleteAsync($"api/lobbies/{Uri.EscapeDataString(code)}");
        return response.IsSuccessStatusCode;
    }
}
