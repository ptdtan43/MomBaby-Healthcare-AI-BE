using System;

namespace MomOi.API.Models.Identity
{
    /// <summary>
    /// Nguồn đưa mẹ đến đăng ký tài khoản, lấy từ UTM trên link mẹ bấm vào lần đầu
    /// (ví dụ một bài viết trên camnang.momoi.com.vn). Mỗi tài khoản có tối đa một bản ghi.
    /// Tài khoản không có bản ghi = không rõ nguồn (vào thẳng, hoặc đăng ký trước khi có tính năng này).
    /// </summary>
    public class UserAcquisition : BaseEntity
    {
        public string UserId { get; set; } = string.Empty;
        public AppUser? User { get; set; }

        /// <summary>utm_source, ví dụ "camnang", "facebook".</summary>
        public string Source { get; set; } = string.Empty;

        /// <summary>utm_medium, ví dụ "article", "video", "group".</summary>
        public string? Medium { get; set; }

        /// <summary>utm_campaign, ví dụ slug bài viết.</summary>
        public string? Campaign { get; set; }

        /// <summary>utm_content, ví dụ vị trí nút "cta_giua".</summary>
        public string? Content { get; set; }

        /// <summary>Lúc trình duyệt của mẹ ghi nhận link có UTM lần đầu (có thể trước ngày đăng ký).</summary>
        public DateTime? FirstSeenAt { get; set; }

        /// <summary>True nếu admin đã sửa nguồn bằng tay; chi tiết từng lần sửa ở <see cref="UserAcquisitionChange"/>.</summary>
        public bool EditedByAdmin { get; set; }
    }

    /// <summary>
    /// Lịch sử mỗi lần admin sửa nguồn của một tài khoản: ai sửa, lúc nào (CreatedAt), giá trị cũ và mới, lý do.
    /// Chỉ thêm, không sửa, không xoá.
    /// </summary>
    public class UserAcquisitionChange : BaseEntity
    {
        public string UserId { get; set; } = string.Empty;
        public string ChangedByUserId { get; set; } = string.Empty;

        public string? OldSource { get; set; }
        public string? OldMedium { get; set; }
        public string? OldCampaign { get; set; }
        public string? OldContent { get; set; }

        public string NewSource { get; set; } = string.Empty;
        public string? NewMedium { get; set; }
        public string? NewCampaign { get; set; }
        public string? NewContent { get; set; }

        public string Reason { get; set; } = string.Empty;
    }
}
