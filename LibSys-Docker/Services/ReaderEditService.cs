using System.Text.RegularExpressions;
using LibSysWeb.Data;
using LibSysWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace LibSysWeb.Services;

public class ReaderEditService
{
    private readonly LibraryDbContext _db;

    public ReaderEditService(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<OperationResult> SaveReaderAsync(int? readerId, ReaderSaveRequest req, string actorUsername)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(req.LastName) || string.IsNullOrWhiteSpace(req.FirstName))
            errors.Add("Прізвище та ім'я є обов'язковими.");

        string lastName = (req.LastName ?? string.Empty).Trim();
        string firstName = (req.FirstName ?? string.Empty).Trim();
        string? middleName = string.IsNullOrWhiteSpace(req.MiddleName) ? null : req.MiddleName.Trim();

        if (string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(firstName))
            errors.Add("Прізвище та ім'я є обов'язковими.");
        if (lastName.Length > 80)
            errors.Add("Прізвище не може перевищувати 80 символів.");
        if (firstName.Length > 80)
            errors.Add("Ім'я не може перевищувати 80 символів.");
        if (middleName != null && middleName.Length > 80)
            errors.Add("По батькові не може перевищувати 80 символів.");

        if (!string.IsNullOrWhiteSpace(lastName) && !CoreExtensions.IsValidPersonName(lastName))
            errors.Add("Прізвище може містити лише літери, пробіли, дефіси та апострофи.");
        if (!string.IsNullOrWhiteSpace(firstName) && !CoreExtensions.IsValidPersonName(firstName))
            errors.Add("Ім'я може містити лише літери, пробіли, дефіси та апострофи.");
        if (middleName != null && !CoreExtensions.IsValidPersonName(middleName))
            errors.Add("По батькові може містити лише літери, пробіли, дефіси та апострофи.");

        string passport = (req.PassportNumber ?? string.Empty).Trim();
        if (!Regex.IsMatch(passport, @"^[a-zA-Zа-яА-ЯіїєґІЇЄҐ0-9]{5,14}$"))
            errors.Add("Некоректний формат паспорта / ID-картки (5–14 літер або цифр).");

        string phone = (req.Phone ?? string.Empty).Trim();
        if (!Regex.IsMatch(phone, @"^\+?\d{10,13}$"))
            errors.Add("Некоректний формат телефону (+ та 10–13 цифр).");

        string? email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim();
        if (email != null && email.Length > 150)
            errors.Add("Email-адреса не може перевищувати 150 символів.");
        if (email != null && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            errors.Add("Некоректний формат email-адреси.");

        var minAgeDate = CoreExtensions.GetKyivToday().AddYears(-14);
        if (req.BirthDate < new DateOnly(1900, 1, 1) || req.BirthDate > minAgeDate)
            errors.Add("Дата народження має бути не ранішою за 01.01.1900, а вік читача — щонайменше 14 років.");

        if (errors.Count > 0)
            return OperationResult.Failure(string.Join(" ", errors));

        bool duplicatePassport = await _db.Readers.AnyAsync(r =>
            r.PassportNumber == passport && (!readerId.HasValue || r.Id != readerId.Value));
        if (duplicatePassport)
            return OperationResult.Failure("Читач із таким номером паспорта / ID вже зареєстрований!");

        if (!readerId.HasValue)
        {
            var reader = new Reader
            {
                LastName = lastName,
                FirstName = firstName,
                MiddleName = middleName,
                PassportNumber = passport,
                Phone = phone,
                Email = email,
                BirthDate = req.BirthDate
            };
            _db.Readers.Add(reader);
            await _db.SaveChangesAsync();

            _db.AuditLogs.Add(new AuditLog
            {
                TableName = "readers",
                RecordId = reader.Id,
                Action = AuditActionType.Insert,
                ActorUsername = actorUsername,
                Details = $"Зареєстровано нового читача: {reader.FullName} (паспорт {reader.PassportNumber})"
            });
            await _db.SaveChangesAsync();

            return OperationResult.Success("Читача успішно зареєстровано.", reader.Id);
        }
        else
        {
            var existing = await _db.Readers.FindAsync(readerId.Value);
            if (existing == null)
                return OperationResult.Failure("Читача не знайдено.");

            existing.LastName = lastName;
            existing.FirstName = firstName;
            existing.MiddleName = middleName;
            existing.PassportNumber = passport;
            existing.Phone = phone;
            existing.Email = email;
            existing.BirthDate = req.BirthDate;

            _db.AuditLogs.Add(new AuditLog
            {
                TableName = "readers",
                RecordId = existing.Id,
                Action = AuditActionType.Update,
                ActorUsername = actorUsername,
                Details = $"Оновлено профіль читача: {existing.FullName}"
            });

            await _db.SaveChangesAsync();
            return OperationResult.Success("Профіль читача збережено.", existing.Id);
        }
    }
}
