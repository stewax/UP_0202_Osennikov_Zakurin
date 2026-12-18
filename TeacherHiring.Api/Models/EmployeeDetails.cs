namespace TeacherHiring.Api.Models;

public sealed record EmployeeDetails(
    ulong EmployeeId, ulong UserId, ulong? ApplicationId,
    string FullName, string LastName, string FirstName, string? MiddleName,
    string? Email, string? Phone, string Position, string? PersonnelNumber,
    string EmploymentStatus, string EmploymentType,
    DateOnly HireDate, DateOnly? ContractEndDate, DateOnly? DismissalDate,
    decimal? Salary, string? Notes, DateTime? CreatedAt, DateTime? UpdatedAt)
{
    // При оформлении сотрудника табельный номер становится логином.
    // Сравниваем в БД, не загружая сущности учётных записей и хеши паролей.
    public static IQueryable<EmployeeDetails> From(IQueryable<Employee> employees) =>
        employees.OrderBy(e => e.User!.LastName).ThenBy(e => e.User!.FirstName).ThenBy(e => e.EmployeeId)
            .Select(e => new EmployeeDetails(
                e.EmployeeId, e.UserId, e.ApplicationId,
                $"{e.User!.LastName} {e.User.FirstName} {e.User.MiddleName}".Trim(),
                e.User.LastName, e.User.FirstName, e.User.MiddleName,
                e.User.Email.Trim().ToUpper() == e.User.Login.Trim().ToUpper() ? null : e.User.Email,
                e.User.Phone != null && e.User.Phone.Trim().ToUpper() == e.User.Login.Trim().ToUpper() ? null : e.User.Phone,
                e.PositionName,
                e.PersonnelNumber != null && e.PersonnelNumber.Trim().ToUpper() == e.User.Login.Trim().ToUpper() ? null : e.PersonnelNumber,
                e.EmploymentStatus, e.EmploymentType, e.HireDate, e.ContractEndDate, e.DismissalDate,
                e.Salary, e.Notes, e.CreatedAt, e.UpdatedAt));
}
