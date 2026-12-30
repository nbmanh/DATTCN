namespace ProjectHub.Web.Models.Entities;

public sealed class BlogPost
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public string Category { get; set; } = "Phương pháp luận";
    public string Summary { get; set; } = "";
    public string Content { get; set; } = "";
    public string ReadTime { get; set; } = "5 phút đọc";
    public string Author { get; set; } = "Ban Giáo vụ";
    public string ThemeColor { get; set; } = "blue";
    public string Emoji { get; set; } = "📝";
    public int Order { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset PublishedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class BannerAd
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public string Subtitle { get; set; } = "SỰ KIỆN NỔI BẬT";
    public string Description { get; set; } = "";
    public string ActionText { get; set; } = "Khám phá ngay";
    public string? ActionUrl { get; set; }
    public string DetailsContent { get; set; } = "";
    public string ExtraInfo { get; set; } = "";
    public string ThemeGradient { get; set; } = "blue";
    public string GraphicIcon { get; set; } = "💼";
    public string GraphicSub { get; set; } = "Thông tin chi tiết";
    public int Order { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class DepartmentContactSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DepartmentName { get; set; } = "Văn phòng Khoa CNTT";
    public string DepartmentSubtitle { get; set; } = "Ban Quản lý Đồ án & Thực tập";
    public string Address { get; set; } = "Tầng 3, Nhà A1, Đại học Vinh (182 Lê Duẩn, TP. Vinh)";
    public string OfficePhone { get; set; } = "(0238) 3855.452";
    public string Hotline { get; set; } = "0988.765.432";
    public string Email { get; set; } = "projecthub.cntt@vinhuni.edu.vn";
    public string WorkingHours { get; set; } = "Thứ 2 – Thứ 6: 08:00 - 11:30 | 14:00 - 17:00";
    public string ZaloGroupName { get; set; } = "Nhóm Zalo Đồ án K63-64";
    public string ZaloGroupNote { get; set; } = "Hơn 450 sinh viên & Cố vấn học tập";
    public string FanpageName { get; set; } = "Khoa Công nghệ Thông tin - Đại học Vinh";
    public string FanpageNote { get; set; } = "Tin tức, học bổng & Sự kiện doanh nghiệp";
    public string AiAssistantNote { get; set; } = "Hỏi đáp quy chế & Biểu mẫu tự động 24/7";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
