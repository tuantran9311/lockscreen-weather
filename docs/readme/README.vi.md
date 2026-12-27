# Lockscreen Weather

[English](../../README.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Русский](README.ru.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-Hans.md) · [繁體中文](README.zh-Hant.md) · **Tiếng Việt**

Widget thời tiết cho màn hình khoá Windows 11. Tối đa 4 địa điểm, không cần tài khoản.

![Bốn thẻ thời tiết trên màn hình khoá Windows 11](../images/lock-screen.png)

![Cửa sổ ứng dụng: thời tiết hiện tại, 24 giờ tới và các ngày sau](../images/weather.png)

*Địa điểm trong ảnh là ví dụ. Nền màn hình khoá đã được thay bằng nền trơn. Ảnh chụp ở giao diện tiếng Anh.*

- Mỗi widget hiện một địa điểm, tối đa 4 địa điểm.
- Thẻ hiện nhiệt độ, tình trạng thời tiết và các mục bạn chọn: cao/thấp nhất, khả năng mưa, cảm nhận, độ ẩm, gió, áp suất, UV, giờ mặt trời mọc/lặn.
- Có cửa sổ ứng dụng xem thời tiết hiện tại, 24 giờ tới và tối đa 10 ngày.
- 9 ngôn ngữ: Anh, Pháp, Đức, Nga, Nhật, Hàn, Trung giản thể, Trung phồn thể và Việt.
- Không quảng cáo, không theo dõi, không có máy chủ riêng. Xem [PRIVACY.md](../../PRIVACY.md) (tiếng Anh).

> Đây là bản đầu (0.9), mới được thử trên một máy chạy Windows 11 26H2 (build 26300). Nếu bạn dùng phiên bản khác, hãy cho chúng tôi biết kết quả.

## Cài đặt

Bạn cần Windows 11 (x64) có hỗ trợ widget trên màn hình khoá, và hai thành phần miễn phí của Microsoft. Bộ cài sẽ tự kiểm tra và đưa đường dẫn tải nếu còn thiếu.

- [.NET 10 Runtime (x64)](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)
- [Windows App Runtime 2.7 (x64)](https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe)

1. Tải `LockscreenWeather-Setup-…-x64.exe` ở trang [Releases](../../../../releases).
2. Nên kiểm tra tệp vừa tải: mở PowerShell, chạy `Get-FileHash .\LockscreenWeather-Setup-*.exe` rồi so với mã SHA-256 ghi ở trang phát hành.
3. Chạy bộ cài. Tệp `.exe` chưa được ký số nên Windows SmartScreen có thể cảnh báo. Nếu mã SHA-256 khớp, chọn **More info → Run anyway**.
4. Quyết định có tin chứng thư hay không (xem bên dưới), rồi hoàn tất cài đặt.

### Về chứng thư

Windows chỉ cài một gói ứng dụng khi tin chứng thư đã ký gói đó. Dự án này dùng chứng thư tự tạo, không mua từ tổ chức cấp chứng thư, nên bộ cài sẽ hỏi bạn trước:

- Nếu đồng ý, chứng thư được thêm vào **Trusted People** cho mọi tài khoản trên máy. Từ đó Windows chấp nhận mọi ứng dụng ký bằng chứng thư này. Chứng thư không bao giờ được thêm vào nhóm gốc tin cậy (Root).
- Nếu không đồng ý, quá trình cài dừng lại và không có gì được cài.
- Khi gỡ ứng dụng, chứng thư cũng được gỡ.

Thumbprint: `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`

## Thiết lập

1. Mở **Lockscreen Weather** từ Start, chọn **Chỉnh sửa widget**, thêm địa điểm rồi lưu.
2. Mở **Cài đặt → Cá nhân hoá → Màn hình khoá → Widget → Thêm widget** của Windows.
3. Thêm widget tên **Weather** của **Lockscreen Weather**, mỗi địa điểm một lần. Microsoft cũng có widget trùng tên; widget của dự án này có hình mặt trời vàng trên nền xanh.
4. Nhấn **Win+L** để xem kết quả.

Widget thêm đầu tiên hiện địa điểm 1, widget thứ hai hiện địa điểm 2, và cứ thế tiếp tục. Màn hình khoá chỉ có 4 chỗ cho widget của tất cả ứng dụng.

| ![Chỉnh sửa widget: địa điểm](../images/edit-places.png) | ![Chỉnh sửa widget: giao diện của thẻ](../images/edit-appearance.png) |
|---|---|

### Cài đặt trong ứng dụng

Trang **Cài đặt** có ngôn ngữ, giao diện, chu kỳ cập nhật và đơn vị.

| ![Trang Cài đặt](../images/settings.png) | ![Danh sách 9 ngôn ngữ](../images/languages.png) | ![Trang Cài đặt bằng tiếng Nhật](../images/settings-ja.png) |
|---|---|---|

## Cập nhật và gỡ cài đặt

**Cập nhật:** chạy bộ cài mới hơn. Địa điểm và các widget đã ghim được giữ nguyên.

**Gỡ:** vào **Cài đặt → Ứng dụng → Ứng dụng đã cài đặt**, gỡ mục **Lockscreen Weather (setup)**. Thao tác này xoá ứng dụng, dữ liệu của nó và chứng thư. .NET và Windows App Runtime được giữ lại vì ứng dụng khác có thể đang dùng.

Nếu gỡ rồi cài lại, bạn cần ghim lại widget.

## Lỗi có thể gặp

| Hiện tượng | Cách xử lý |
|---|---|
| Widget mất tên hoặc biểu tượng trong Cài đặt Windows | Đóng rồi mở lại trang Cài đặt. Nếu vẫn lỗi, hãy gỡ widget đó và ghim lại. |
| Thẻ báo ô này chưa có địa điểm | Số widget nhiều hơn số địa điểm. Hãy thêm địa điểm trong ứng dụng hoặc gỡ bớt widget. |
| "Cũ", "Mất mạng" hoặc "Lỗi dữ liệu" | Thẻ giữ dữ liệu nhận được gần nhất và ghi rõ giờ. Lần làm mới thành công kế tiếp sẽ tự hết. |
| Chữ Hán hiện theo kiểu Nhật trên màn hình khoá | Xem bên dưới. |

**Giới hạn đã biết**

- Trong Windows, widget luôn có tên "Weather" ở mọi ngôn ngữ.
- Máy dùng để thử có tiếng Nhật trong danh sách ngôn ngữ Windows, và thẻ tiếng Trung trên máy đó hiện kiểu chữ Nhật. Chữ vẫn đọc được nhưng khác vài nét. Máy đặt tiếng Trung có lẽ hiện đúng, chưa kiểm được.
- Các bản dịch chưa được người bản ngữ đọc lại. Rất mong bạn góp ý.
- Các nguồn cần API key riêng đã có trong mã nguồn nhưng đang tắt, vì chưa được thử bằng tài khoản thật.

## Dữ liệu thời tiết

- [Open-Meteo](https://open-meteo.com/) là nguồn chính (CC BY 4.0). Việc tìm địa điểm cũng dùng Open-Meteo, với dữ liệu từ [GeoNames](https://www.geonames.org/).
- [MET Norway](https://api.met.no/) là nguồn dự phòng khi Open-Meteo không phản hồi (CC BY 4.0).

**API miễn phí của Open-Meteo chỉ dành cho mục đích phi thương mại.** Giấy phép MIT áp dụng cho mã nguồn của dự án, không áp dụng cho dữ liệu thời tiết.

Dự báo có thể sai. Đừng dựa vào ứng dụng này cho các quyết định liên quan đến an toàn.

## Hỗ trợ và đóng góp

Báo lỗi và đề xuất ở mục [Issues](../../../../issues). Muốn tự build hoặc sửa bản dịch, xem [CONTRIBUTING.md](../../CONTRIBUTING.md). Lỗi bảo mật thì xem [SECURITY.md](../../SECURITY.md). Các tài liệu này viết bằng tiếng Anh.

## Giấy phép

[MIT](../../LICENSE). Biểu tượng thời tiết là Fluent Emoji của Microsoft, cũng theo giấy phép MIT. Chi tiết: [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

Dự án không liên kết với Microsoft, Open-Meteo hay MET Norway.
