# 🚀 HƯỚNG DẪN KHỞI CHẠY & VẬN HÀNH DỰ ÁN HRM SYSTEM (.NET 10)
*Dành cho lập trình viên mới (Onboarding Developer Guide)*

Chào mừng bạn đến với đội ngũ phát triển dự án **Hệ thống Quản lý Nhân sự (HRM System)**! Dưới đây là ghi chép chi tiết, từng bước một từ khi clone code từ GitHub về cho đến khi ứng dụng chạy thành công trên máy của bạn.

---

## Mở ứng dụng HRM trên Windows

Khi máy đã có bản build và cấu hình môi trường dùng chung, mở `run_windows_app.bat` ở thư mục gốc để chạy API, web và ứng dụng WinForms **HRM - Hệ thống Quản lý Nhân sự**. Nếu chỉ cần gỡ lỗi WinForms trong Visual Studio, mở môi trường dùng chung trước rồi chạy F5 khi cửa sổ WinForms đã đóng.

## Mở môi trường HRM dùng chung

Nếu workspace đã có các bản build và cấu hình HTTPS cục bộ, mở **PowerShell 7.4 trở lên** tại thư mục dự án rồi chạy lệnh sau.

    .\tools\Start-HrmShared.ps1

Lệnh lấy cấu hình SQL từ `appsettings.json` của bản WinForms, kiểm tra API và web qua HTTPS rồi mở WinForms. Truy cập web tại https://127.0.0.1:3001/login. Có thể chạy lại lệnh để dùng các tiến trình HRM đang chạy.

Trình duyệt cần tin cậy CA cục bộ của môi trường HTTPS. Lệnh khởi động kiểm tra kết nối bằng CA ở `-TlsCa`. Thiết lập độ tin cậy cho trình duyệt được quản lý trên máy Windows.

Cắm điện thoại đã cho phép USB debugging và thêm `-AndroidUsb` để cài và mở bản APK USB cùng lúc. Xem [hướng dẫn Android](../mobile/README.md).

Các bản build chuẩn bị trên máy nằm dưới `.demo/local-current`. Dùng `-ApiAssembly`, `-WebDist`, `-WindowsDirectory`, `-TlsKey` và `-TlsCa` khi cấu hình của máy dùng đường dẫn khác. API cần cơ sở dữ liệu đã được cập nhật schema. Nhật ký khởi động API và web được lưu trong `.demo/local-current/launcher-<cổng API>-<cổng web>`.

### Nâng cấp cơ sở dữ liệu được tạo bằng tệp SQL cũ

Đường nâng cấp này dành cho cơ sở dữ liệu được tạo bằng `db/docs/HRM_Database.sql` trước khi có lịch sử EF Core. Chạy ở thư mục gốc dự án với Python 3, `sqlcmd`, .NET SDK và tài khoản Windows được phép đọc nguồn, tạo cơ sở dữ liệu đích trên cùng SQL Server.

```powershell
dotnet tool restore
python -B scripts/migrate_pure_legacy_sql.py --server . --source HRM_System --target HRM_Windows_Upgraded
```

Công cụ tạo một cơ sở dữ liệu Windows theo phiên bản mới, chuyển dữ liệu từ 29 bảng và đối soát từng bảng trước khi xác nhận. Mã nhân viên, số tiền 0 đồng và tài khoản Windows được giữ. Nội dung nhận xét hiệu suất được đưa vào trường mới. Xếp hạng, người đánh giá và ghi chú cũ được giữ trong `legacy_archive.HieuSuatNhanVien`.

Dùng một tên đích chưa tồn tại. Nguồn được đọc trong lúc chuyển và cấu hình các ứng dụng được giữ nguyên. Khi dữ liệu nguồn vi phạm ràng buộc của phiên bản mới, công cụ báo lỗi và hoàn tác lần sao chép. Ví dụ, trường ngày trước đây cho phép bỏ trống cần được rà soát nếu phiên bản mới yêu cầu giá trị. Chỉ đổi cấu hình sau khi đã đối soát đích. Để chuẩn bị một bản demo dùng chung với API, dùng tên đích theo dạng `HRM_Desktop_Demo_` và 32 ký tự hex rồi chạy chức năng `share-desktop` của [công cụ chuyển dữ liệu](../ops/migration/Program.cs) với nguồn và đích đều trỏ vào bản demo vừa tạo.

Để diễn tập trên dữ liệu mẫu độc lập, chạy `./scripts/verify_pure_legacy_sql.ps1 -Server . -CheckShared`. Lệnh dựng bản thử từ tệp SQL gốc, kiểm tra dữ liệu sau nâng cấp, xác minh liên kết dữ liệu dùng chung với API, thử một bản ghi không tương thích và dọn các cơ sở dữ liệu do lượt thử tạo.

### Kiểm tra mạng khi vào và ra ca

Màn hình **Mạng chấm công** quản lý các địa chỉ IPv4 và dải IPv4/CIDR trong bảng `dbo.ChinhSach` dùng chung với WinForms. Đặt `AttendanceNetworks__Enforce=true` cho API khi triển khai kiểm tra mạng. API chỉ tạo bản ghi chấm công nếu địa chỉ nguồn thuộc danh sách đang áp dụng. Danh sách trống hoặc chưa có bảng chính sách sẽ chặn thao tác vào và ra ca.

Với kết nối trực tiếp, API dùng địa chỉ nguồn của kết nối. Nếu API nằm sau reverse proxy, khai báo từng địa chỉ của proxy bằng `AttendanceNetworks__TrustedProxies__0`, `AttendanceNetworks__TrustedProxies__1` và các mục tiếp theo. Proxy cần ghi lại địa chỉ của kết nối ở mục cuối của `X-Forwarded-For`. Chỉ khai báo proxy do đơn vị vận hành kiểm soát và giới hạn cổng API để lưu lượng đi qua proxy theo thiết kế triển khai.

Khi truy cập bằng web preview cục bộ hoặc Android qua ADB reverse, API nhìn thấy đường kết nối loopback. Mặc định launcher giữ chế độ kiểm tra mạng API tắt cho luồng chạy thử này. Kiểm thử chính sách mạng bằng một kết nối có địa chỉ nguồn phù hợp với danh sách công ty trước khi bật trong môi trường dùng thật.

## 🛠️ 1. Chuẩn Bị Môi Trường

Trước khi bắt đầu, hãy đảm bảo máy tính của bạn đã cài đặt các công cụ sau:

1.  **Visual Studio 2022** (Phiên bản Community/Professional/Enterprise).
    *   *Lưu ý:* Khi cài đặt hoặc chỉnh sửa Visual Studio, hãy tích chọn **.NET Desktop Development** và cài **.NET 10 SDK** theo `global.json`.
2.  **SQL Server** (Có thể sử dụng SQL Server LocalDB đi kèm với Visual Studio hoặc SQL Server Express / Developer / Enterprise).
    *   Đảm bảo Service của SQL Server đang hoạt động (`Running`).
    *   Cho phép kết nối bằng quyền **Windows Authentication** (hoặc SQL Server Authentication nếu bạn muốn cấu hình riêng).

---

## 💻 2. Các Bước Khởi Chạy Dự Án (Step-by-Step)

Dự án này đã được tối ưu hóa tối đa cho nhà phát triển mới bằng cơ chế **Auto-Migration** và **Auto-Seeding** (Tự động tạo cơ sở dữ liệu và nạp dữ liệu mẫu). Bạn chỉ cần thực hiện 5 bước đơn giản sau:

### Bước 1: Mở Solution
1.  Truy cập thư mục dự án vừa clone về.
2.  Mở thư mục `db/src`.
3.  Nhấp đúp chuột vào file **`HRM.sln`** để mở toàn bộ dự án bằng **Visual Studio 2022**.

### Bước 2: Thiết Lập Startup Project
1.  Tại giao diện Visual Studio, quan sát cửa sổ **Solution Explorer** (thường nằm ở phía bên phải màn hình).
2.  Tìm project có tên **`HRM.GUI`** (đây là tầng giao diện người dùng).
3.  Nhấp chuột phải vào **`HRM.GUI`** và chọn **`Set as Startup Project`**.
4.  Bạn sẽ thấy tên project `HRM.GUI` được **in đậm** lên, báo hiệu đây sẽ là điểm bắt đầu khi chạy ứng dụng.

### Bước 3: Cấu Hình Connection String (Nếu Cần)
Dự án đã có cơ chế dự phòng kết nối tự động (`FallbackConnection`) kết nối đến SQL Server cục bộ:
*   Mặc định: `Server=.;Database=HRM_System;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True` (Kết nối tới instance SQL mặc định dấu chấm `.` hoặc `localhost` sử dụng Windows Authentication).

👉 **NẾU bạn sử dụng SQL Server LocalDB hoặc SQL Express khác tên mặc định:**
Hãy tạo một file `appsettings.json` nằm ngay trong thư mục gốc của project **`HRM.GUI`** với nội dung như sau:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=HRM_System;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  }
}
```
*(Thay thế `(localdb)\\MSSQLLocalDB` bằng tên Instance SQL Server của bạn, ví dụ: `.\\SQLEXPRESS`)*

### Bước 4: Nhấn Start và Đợi Phép Màu
1.  Nhấn nút **Start (Mũi tên màu xanh lá cây)** trên thanh công cụ của Visual Studio hoặc nhấn phím **`F5`** trên bàn phím.
2.  Lúc này, Visual Studio sẽ biên dịch mã nguồn của 5 Layer.
3.  **Tự động tạo Database:** Trong lần chạy đầu tiên, mã nguồn tại `Program.cs` sẽ kích hoạt EF Core Migration để:
    *   Tạo mới hoàn toàn Database có tên **`HRM_System`** trong SQL Server của bạn.
    *   Áp dụng toàn bộ cấu trúc bảng từ các Class Entity.
    *   **Auto-Seed Data:** Nạp sẵn các vai trò (Roles), cấu hình mặc định, và tài khoản Quản trị viên mẫu.

### Bước 5: Đăng Nhập Hệ Thống
Sau khi hoàn tất quá trình khởi tạo (mất khoảng 3-5 giây trong lần đầu), Form Đăng nhập sẽ xuất hiện. Hãy đăng nhập bằng tài khoản Admin mặc định:
*   **Tên đăng nhập (Username):** `admin`
*   **Mật khẩu (Password):** `admin123`

---

## 🏗️ 3. Tìm Hiểu Cấu Trúc Dự Án (Kiến Trúc N-Tier 5 Tầng)

Để có thể bắt tay vào code mà không làm rối loạn hệ thống, bạn cần hiểu rõ vai trò của từng project (Layer) trong Solution:

```mermaid
graph TD
    GUI[HRM.GUI - Giao diện WinForms] --> BLL[HRM.BLL - Logic Nghiệp Vụ Services]
    BLL --> DAL[HRM.DAL - Kết nối Database Repositories]
    DAL --> DB[(SQL Server)]
    Common[HRM.Common - DTOs & Helpers] -.-> GUI
    Common -.-> BLL
    Common -.-> DAL
```

| Project (Tên Layer) | Vai Trò & Nhiệm Vụ | Quy Tắc Lập Trình Quan Trọng |
| :--- | :--- | :--- |
| **`HRM.Domain`** | **Thực thể (Entities)**: Định nghĩa cấu trúc bảng Database dưới dạng Class C#. | **Cấm** viết logic xử lý, kết nối database hay thư viện ngoài ở đây. Chỉ chứa các properties định nghĩa cột. |
| **`HRM.DAL`** | **Tầng Dữ Liệu (Data Access)**: Làm việc trực tiếp với SQL qua `HrmDbContext` và các `Repository`. Cấu hình database qua Fluent API tại thư mục `Configurations/`. | **Cấm** dùng DataAnnotations (Attributes) cho các quan hệ phức tạp. Mọi cấu hình độ dài chữ, khóa ngoại, khóa chính phải nằm trong cấu hình Fluent API. |
| **`HRM.BLL`** | **Tầng Logic (Business Logic)**: Não bộ xử lý nghiệp vụ, kiểm tra ràng buộc (Validation), tính toán lương, chấm công... | Đây là nơi **duy nhất** chứa logic nghiệp vụ. Nhận dữ liệu từ GUI, xử lý xong thì gọi xuống DAL để lưu trữ. |
| **`HRM.GUI`** | **Giao diện (Presentation)**: Các Form WinForms, Controls và giao diện người dùng tương tác trực tiếp. | **CẤM TUYỆT ĐỐI** gọi trực tiếp `DbContext` hay `Repository` từ GUI. Mọi thao tác phải thông qua các `I...Service` ở tầng BLL. |
| **`HRM.Common`** | **Tiện ích chung (Shared)**: Chứa các Helper dùng chung (như mã hóa BCrypt), các DTOs (Data Transfer Objects) vận chuyển dữ liệu giữa các tầng. | Tránh thêm các dependencies phức tạp vào tầng này để giữ nó nhẹ nhàng và dùng chung tối ưu. |

---

## ⚠️ 4. Các Quy Tắc Sống Còn Cần Tuân Thủ (Strict Coding Rules)

Khi viết code mới hoặc sửa đổi code cũ, hãy luôn ghi nhớ các nguyên tắc cốt lõi sau để tránh bị leader "reject pull request":

1.  **Quy ước đặt tên (Naming Conventions):**
    *   **Interface:** Luôn bắt đầu bằng ký tự `I` (Ví dụ: `ITaiKhoanService`, `INhanVienRepository`).
    *   **Repository:** Tên class kết thúc bằng chữ `Repository` (Ví dụ: `NhanVienRepository`).
    *   **Service:** Tên class kết thúc bằng chữ `Service` (Ví dụ: `AuthService`).
    *   **Fluent API Configuration:** Tên class kết thúc bằng chữ `Configuration` (Ví dụ: `PhongBanConfiguration`).
2.  **Khóa chính (Primary Key):** Luôn đặt tên theo định dạng `Ma + [Tên Thực Thể]` (Ví dụ: `MaNhanVien` kiểu `int` tự tăng, `MaTaiKhoan`).
3.  **Tạo/Thay đổi bảng Database:**
    *   **Cấm sửa database thủ công** bằng SQL Server Management Studio (SSMS). Dự án dùng **Code-First**.
    *   Mọi thay đổi cấu trúc bảng phải được cập nhật ở `HRM.Domain`, cấu hình ở `HRM.DAL/Configurations` và chạy lệnh tạo Migration trong **Package Manager Console** của Visual Studio:
        ```bash
        Add-Migration <TenMigrationDescription> -Project HRM.DAL -StartupProject HRM.GUI
        ```
    *   Sau đó cập nhật cơ sở dữ liệu:
        ```bash
        Update-Database -Project HRM.DAL -StartupProject HRM.GUI
        ```
4.  **Bảo mật:** Mật khẩu người dùng được mã hóa tự động bằng thư viện `BCrypt.Net-Next` ở tầng Common. Không bao giờ lưu trữ mật khẩu dưới dạng văn bản thuần (Plain Text).

Chúc bạn có những trải nghiệm lập trình tuyệt vời với dự án HRM System! Nếu gặp bất kỳ khó khăn nào trong quá trình chạy thử hoặc phát triển tính năng, hãy thoải mái hỏi tôi nhé! 🚀
