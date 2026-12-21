namespace aspcoreFirstApp.Data;

// Noms des rôles centralisés : évite les fautes de frappe dans [Authorize(Roles = ...)]
public static class Roles
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";
}
