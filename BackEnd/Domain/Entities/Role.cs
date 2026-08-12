namespace LanguageInstitute.Domain.Entities;

public class Role : BaseEntity
{
    private Role() { }

    public string Name { get; private set; } = string.Empty;

    public ICollection<User> Users { get; private set; } = new List<User>();

    public static Role Create(string name, int? currentUserId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new Common.DomainException("Role name is required.");

        var role = new Role { Name = name.Trim() };
        role.MarkCreated(currentUserId);
        return role;
    }
}
