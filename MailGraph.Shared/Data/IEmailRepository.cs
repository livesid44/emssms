using MailGraph.Shared.Models;

namespace MailGraph.Shared.Data;

public interface IEmailRepository
{
    Task<IEnumerable<EmailRecord>> GetAllEmailsAsync(int page = 1, int pageSize = 50);
    Task<EmailRecord?> GetEmailByIdAsync(string id);
    Task<int> GetEmailCountAsync();
    Task<IEnumerable<EmailRecord>> SearchEmailsAsync(string searchTerm, int page = 1, int pageSize = 50);
}
