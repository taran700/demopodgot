namespace ChudoObuv.Models
{
    public class User { public int Id { get; set; } public string LastName { get; set; } public string FirstName { get; set; } public string Patronymic { get; set; } public string Login { get; set; } public int RoleId { get; set; } public string Role { get; set; } public string FullName { get { return LastName + " " + FirstName + " " + Patronymic; } } }
}