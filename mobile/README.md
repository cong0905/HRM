# Chạy HRM trên Android

Ứng dụng Android dùng API và web HRM qua cùng một địa chỉ HTTPS. Dữ liệu do API đọc và ghi vào SQL Server dùng chung với WinForms.

## Chạy thử qua USB

1. Khởi động môi trường HRM bằng `.\tools\Start-HrmShared.ps1` từ thư mục dự án hoặc giữ máy chủ hiện có đang chạy tại https://127.0.0.1:3001.
2. Kết nối điện thoại Android bằng cáp dữ liệu. Bật **USB debugging** và chấp nhận yêu cầu kết nối trên điện thoại.
3. Chạy lệnh sau từ thư mục gốc dự án trong PowerShell.

       .\tools\Connect-HrmAndroidUsb.ps1

Lệnh cài và mở bản `.demo/local-current/HRM-Android-USB.apk` trên điện thoại. Có thể dùng `-Serial` để chọn thiết bị và `-AdbPath` nếu ADB nằm ngoài PATH. Giữ kết nối USB và máy chủ HRM đang chạy trong thời gian sử dụng bản này.

## Đóng gói lại bản USB

Từ thư mục `mobile`, cài dependency bằng `npm ci`. Cần JDK, Android SDK và một tệp **chứng chỉ CA công khai dạng PEM** đã ký chứng chỉ máy chủ HTTPS hợp lệ cho địa chỉ `127.0.0.1`. Bản USB chỉ dùng CA này cho kết nối tới địa chỉ loopback. [Cấu hình bảo mật mạng Android](https://developer.android.com/privacy-and-security/security-config)

    $env:EXPO_PUBLIC_API_URL = 'https://127.0.0.1:3001'
    $env:EXPO_PUBLIC_HRM_WEB_URL = $env:EXPO_PUBLIC_API_URL
    $env:HRM_ANDROID_LOOPBACK_CA = '<đường dẫn tới tệp CA công khai>'
    npx expo prebuild --platform android --no-install
    Set-Location android
    .\gradlew.bat :app:assembleRelease '-PreactNativeArchitectures=x86_64,arm64-v8a'

APK nằm ở `android/app/build/outputs/apk/release/app-release.apk` tính từ thư mục `mobile`. Truyền đường dẫn APK và CA bằng `-ApkPath` và `-CaPath` khi chạy lệnh kết nối. Bản USB dùng chữ ký thử nghiệm.

## Đóng gói cho máy chủ triển khai

Đặt `EXPO_PUBLIC_API_URL` và `EXPO_PUBLIC_HRM_WEB_URL` thành cùng địa chỉ HTTPS mà điện thoại có thể truy cập. Xóa biến `HRM_ANDROID_LOOPBACK_CA` khỏi môi trường trước khi chạy lại Expo prebuild. Máy chủ triển khai cần chứng chỉ HTTPS được thiết bị tin cậy. API phải kết nối tới cơ sở dữ liệu HRM dùng chung. Cấu hình khóa ký phát hành trước khi đóng gói để phân phối.
