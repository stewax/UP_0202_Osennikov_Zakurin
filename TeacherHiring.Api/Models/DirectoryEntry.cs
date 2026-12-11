namespace TeacherHiring.Api.Models;

public record DirectoryEntry(ulong EmployeeId, string FullName, string Position)
{
    public static IQueryable<DirectoryEntry> From(IQueryable<Employee> employees) =>
        employees.OrderBy(e => e.User!.LastName).ThenBy(e => e.User!.FirstName).ThenBy(e => e.EmployeeId)
            .Select(e => new DirectoryEntry(e.EmployeeId,
                $"{e.User!.LastName} {e.User.FirstName} {e.User.MiddleName}".Trim(), e.PositionName));
}
