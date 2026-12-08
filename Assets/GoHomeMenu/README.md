# GO HOME — menu và màn chơi trong một scene

Mở Assets/Scenes/SampleScene.unity. Cấu trúc theo cách tổ chức UI của WannaSitHere-Refactor:

- MainMenuCanvas: toàn bộ UI menu có sẵn, chỉnh trực tiếp trong scene; không còn là prefab instance.
- InGameUICanvas: UI màn chơi gốc, dùng lại qua các lần PLAY và Replay.
- UIManager: điều khiển chuyển hai screen; MenuController giữ hành vi menu và tiến trình hiện có.
- WorldRoot > LevelLayout > GameManager: GridManager và bố cục nguồn để tiếp tục xếp level.
- SharedUICanvas: Settings gốc dùng chung; AudioManager giữ âm thanh và cài đặt.

Khi chưa Play, chọn UIManager > Preview Screen > Menu hoặc Level để hiện phần muốn chỉnh.
Có thể bật/tắt trực tiếp các canvas trong Hierarchy; trình quản lý không liên tục ghi đè thao tác này khi chỉnh sửa.
Không thêm hai nút Chỉnh Menu / Xếp Level.

PLAY từ menu mới tạo bàn chơi dưới WorldRoot trong chính SampleScene. Về menu dọn ván; PLAY lại bắt đầu từ đầu.
Hai canvas giữ nguyên và không tạo scene phụ. Không còn phải chuyển sang LevelTemplate để làm level.

Để xếp level: mở Puzzle > Level Manager hoặc chọn GridManager > Mở Level Manager.
Chỉnh Start/End, vật cản và bộ bài bằng GridManager như trước. Save Current Layout as Level lưu dữ liệu.
Play Saved Level thử level đã lưu; Play thường khi đang xem Level thử bố cục đang xếp, kể cả chưa lưu.
Chuyển Preview Screen về Menu để Play từ menu.

Bản sao trước chuyển đổi và scene LevelTemplate cũ nằm tại CodeBackups/Friend-Structure-20261015.
Các level đã lưu giữ nguyên; cả scenePath cũ của dữ liệu level đều được hỗ trợ trong scene chính.
Tham khảo: https://github.com/duktofn/WannaSitHere-Refactor/blob/main/Assets/Game/View/UI/UIManager.cs

## Chỉnh bố cục

Dừng Play, mở Hierarchy: MainMenuCanvas > SafeArea.

- GoHomeLogo: chỉnh vị trí và kích thước logo bằng Rect Transform.
- PlayButton: chỉnh vị trí, kích thước và hai nhãn PLAY / LEVEL.
- BottomNavigation: chỉnh SHOP, MAP và SETTINGS.
- MapViewport: chỉnh vùng bản đồ. GoHomeMapMask bám theo mép cong dưới logo.
- Avatar, CoinCounter, CompletionCounter: chỉnh các thành phần phía trên.

Lưu scene sau khi chỉnh. Khi Play, code dùng lại UI có sẵn và giữ bố cục bạn đã chỉnh.
Các hàng level tự cập nhật theo tiến trình và được tái sử dụng khi cuộn.
Menu luôn dùng các component được lưu sẵn trong scene; đã bỏ nhánh tạo UI lúc chạy.
Menu đã có sẵn trong scene, không cần chạy công cụ tạo lại menu.

## Tiến trình

Game giữ cách lưu tiến trình hiện có. PLAY vào màn chưa hoàn thành; màn đã thắng được bỏ qua.
Đang chơi mà Back to Menu hoặc ESC về menu, rồi PLAY lại: level đó bắt đầu từ đầu, dựng lại bàn và các mảnh, trả đủ thời gian và xóa trạng thái booster của ván cũ.
Đóng Settings để tiếp tục chơi vẫn giữ nguyên ván đang dở. Tiến trình các level đã thắng và cài đặt âm thanh không bị reset.
Preview khi dừng Play dùng level 1 làm mẫu bố cục. Khi Play, menu đọc tiến trình thật.
Không lưu vị trí block của ván đang dở qua lần đóng ứng dụng.
Puzzle > Reset Progress to Level 1 hoặc nút tương ứng trong Level Manager chỉ reset khi bạn bấm.
Reset xóa đúng hai khóa Puzzle.LevelProgress.v1 và GoHome.Menu.LastPlayedLevel.v1, giữ cài đặt âm thanh.

Số màn lấy từ LevelLibrary.Capacity. SHOP vẫn tắt vì chưa có hệ thống cửa hàng.
SETTINGS dùng panel hiện có. Back to Menu và ESC mở menu.

## Ảnh và kiểm tra

GoHomeRibbon.png là ảnh logo riêng, nền trong suốt, được tách từ atlas bằng công cụ imagegen.
Prompt: "Extract only the red GO HOME ribbon; preserve the yellow lettering and gently curved lower edge; transparent background, minimal padding, no other atlas objects."
Atlas cũ vẫn dùng cho các thành phần còn lại.
Sprite và font sinh ra được lưu trong Resources/GoHomeMenu/Generated để scene/prefab giữ được tham chiếu.

Đã biên dịch nhánh Editor và Player; render 1080x2340 và 1080x1920;
thử Play trong Unity, PLAY, Settings trong game, Back to Menu và Settings từ menu.
Bản sao trước sửa và ảnh kiểm tra nằm trong CodeBackups/Menu-Editable-20261014.
Đã gỡ các script cài đặt giao diện dùng một lần sau khi lưu component vào scene/prefab.

## Sau đợt dọn 15/10/2026

GridManager giữ Collider2D/Physics2D có sẵn để chọn và đặt mảnh. Vật cản dùng Obstacle.prefab.
SecretCard và lớp che được lưu trên prefab đường đi; chỉnh hình ảnh/chữ bằng các component trong prefab.
Các hàng level menu mở rộng bằng cách nhân bản hàng mẫu có sẵn, giữ Button, Image và TMP.
Chỉnh Start/End khi layout đang ẩn vẫn dùng đúng các endpoint cũ; endpoint mới được giữ trong LevelLayout.
Các công cụ tạo/sửa UI một lần, prefab menu không dùng và scene Recovery đã được gỡ khỏi Assets.
Báo cáo và bản sao trước dọn: CodeBackups/Cleanup-20261015.
