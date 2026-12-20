namespace aspcoreFirstApp.Models.VM;

public class CustomerIndexViewModel
{
    public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string MembershipTypeName { get; set; } = string.Empty;
    public int DiscountPercent { get; set; }
}
