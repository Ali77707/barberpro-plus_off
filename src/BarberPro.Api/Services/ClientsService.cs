using System.Linq.Expressions;

using BarberPro.Api.Common;
using BarberPro.Api.Data;
using BarberPro.Api.Entities;
using BarberPro.Shared;

using Microsoft.EntityFrameworkCore;

namespace BarberPro.Api.Services;

// Клиенты. Читаю через EF, а добавляю, меняю и удаляю навсегда процедурами
// sp_client_add / sp_client_update / sp_client_delete из 02_logic.sql
public class ClientsService(AppDbContext db)
{
    private static readonly Expression<Func<Client, ClientDto>> ToDto = c => new ClientDto(
        c.ClientId, c.DisplayName, c.Phone, c.Email, c.BirthDate, c.Notes,
        c.CreatedAt, c.Appointments.Count, c.DeletedAt);

    private static readonly Dictionary<string, Expression<Func<Client, object?>>> SortFields = new()
    {
        ["id"] = c => c.ClientId,
        ["name"] = c => c.DisplayName,
        ["phone"] = c => c.Phone,
        ["created"] = c => c.CreatedAt,
    };

    public Task<PagedResult<ClientDto>> ListAsync(ClientListQuery q)
    {
        var query = db.Clients.WithTrash(q.Deleted);
        if (q.Search.Like() is { } like)
        {
            query = query.Where(c => EF.Functions.ILike(c.DisplayName, like)
                                     || EF.Functions.ILike(c.Phone, like)
                                     || (c.Email != null && EF.Functions.ILike(c.Email, like)));
        }
        return query.SortBy(q.Sort, SortFields, "name").ToPagedAsync(q, ToDto);
    }

    public async Task<ClientDto> GetAsync(int id) =>
        await db.Clients.IgnoreQueryFilters().Where(c => c.ClientId == id).Select(ToDto).SingleOrDefaultAsync()
        ?? throw ApiException.NotFound("Клиент");

    public async Task<ClientDto> CreateAsync(ClientSaveRequest r)
    {
        var id = await db.CallAsync<int>(
            "CALL sp_client_add(@name, @phone, @email, @birth, @notes, NULL)",
            ("name", r.DisplayName), ("phone", r.Phone), ("email", r.Email),
            ("birth", r.BirthDate), ("notes", r.Notes));
        return await GetAsync(id);
    }

    public async Task<ClientDto> UpdateAsync(int id, ClientSaveRequest r)
    {
        var realName = await db.Clients.Where(c => c.ClientId == id).Select(c => c.DisplayName).SingleOrDefaultAsync()
                       ?? throw ApiException.NotFound("Клиент");
        // админ видит ФИО клиента скрытым; если он его не менял, отправляю в процедуру настоящее
        var name = r.DisplayName.Trim() == PersonalData.MaskName(realName) ? realName : r.DisplayName;
        await db.CallAsync<object>("CALL sp_client_update(@id, @name, @phone, @email, @birth, @notes)",
            ("id", id), ("name", name), ("phone", r.Phone), ("email", r.Email),
            ("birth", r.BirthDate), ("notes", r.Notes));
        return await GetAsync(id);
    }

    public Task TrashAsync(int id) => db.MoveToTrashAsync<Client>(c => c.ClientId == id, "Клиент");

    public Task RestoreAsync(int id) => db.RestoreAsync<Client>(c => c.ClientId == id, "Клиент");

    // процедура сама не даст удалить клиента с записями (RAISE EXCEPTION → 409)
    public async Task DeleteForeverAsync(int id)
    {
        if (!await db.Clients.IgnoreQueryFilters().AnyAsync(c => c.ClientId == id))
        {
            throw ApiException.NotFound("Клиент");
        }
        await db.CallAsync<object>("CALL sp_client_delete(@id)", ("id", id));
    }
}
