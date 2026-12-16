# Ngân hàng câu hỏi giám khảo

Mỗi nhóm là một ngân hàng: mỗi lượt chỉ rút **một** câu. Móc cụ thể tự chọn từ code thật của repo theo gợi ý "Tìm móc ở" của từng nhóm. Đáp án luôn tự tra từ source lúc chấm.

## A. Hành vi

Cho input và vai cụ thể (dùng tài khoản/dữ liệu demo của repo), hỏi **một** kết quả quan sát được: UI hiện gì, reload thì còn gì, hoặc lỗi dừng ở tầng nào và trả mã/thông báo gì.

Tìm móc ở: tài khoản demo và dữ liệu seed; các nhánh lỗi trong controller/service; thao tác của người không đủ quyền hoặc trên tài nguyên ở sai trạng thái.

## B. Database

1. Bắt vẽ ERD chính **từ trí nhớ** (bảng, PK, quan hệ của hai luồng lõi).
2. Lượt sau: lấy **một bản ghi** cụ thể, hỏi cột nối, PK/FK, bội số hoặc bảng trung gian.
3. Cho người học tự mở schema để kiểm điều vừa nói, rồi tự nêu chỗ mình nhớ sai.

Tìm móc ở: khoá ghép, unique index, check constraint, cột lưu dữ liệu "chụp" tại một thời điểm, quan hệ nhiều-nhiều, cột có converter hoặc kiểu đặc biệt.

## C. Phần việc và tác giả

1. Hỏi người học đã làm đoạn nào.
2. Lượt sau: yêu cầu chỉ `file:symbol` hoặc PR/diff.
3. **Dòng bất kỳ:** chọn ngẫu nhiên một dòng trong file người học nhận là của mình, hỏi: dòng này làm gì, xoá nó thì test nào đỏ hoặc người dùng thấy gì. Đây là cách hội đồng kiểm "code này AI viết hay em viết".
4. Hỏi phần chung hoặc hợp đồng với phần bạn khác làm (route, DTO, mã lỗi, class dùng chung).
5. **Đổi vai:** yêu cầu trình bày luồng của một bạn khác ở mức hợp đồng: gọi API nào, nhận gì, lỗi gì.

## D. Tại sao / đổi đề

- Nói khái quát thì bắt chỉ ra **cơ chế**; kể thuộc code thì hỏi **tác động tới người dùng**.
- **Bắt buộc** hỏi ít nhất một **điểm gãy** sát repo: request trùng, thao tác đồng thời, sai quyền, hoặc lỗi giữa chừng. Hỏi ở **hai lượt riêng**:
  1. Sản phẩm cần bảo đảm điều gì?
  2. Bản hiện tại thực sự bảo đảm điều gì, dựa vào đâu (dòng code, ràng buộc DB, test)? Test tuần tự không chứng minh ca đồng thời.
- **Phạm vi:** so với đề gốc còn thiếu gì, vì sao bỏ, và nếu làm tiếp thì cắm vào đâu.

Tìm móc ở: thao tác trừ/cộng số lượng, thanh toán, job chạy nền, transaction nhiều bước, kiểm tra quyền và quyền sở hữu tài nguyên, token còn hạn sau khi quyền đã đổi.

## E. Debug

Dùng bug tái hiện được hoặc **ca biên có thật**, kể cả khi hệ thống đang xử lý đúng.

1. Cho người học **dự đoán** kết quả trước.
2. Yêu cầu chọn **một phép kiểm** phân biệt được hai nguyên nhân (breakpoint, log, câu SQL, một test cụ thể, gọi API trực tiếp).
3. Chờ output thật. Đoán đúng vẫn phải chỉ ra bằng chứng. Không chỉ nguyên nhân trước.

Biến thể có đồng ý trước: trong bản sao luyện tập (xem F), bạn có thể cài **một** bug nhỏ rồi cho người học săn. Chỉ làm khi người học đồng ý và đã xác nhận đúng bản sao; không bao giờ cài vào thư mục demo.

## F. Sửa tại chỗ

Giao một thay đổi nhỏ, kèm **một ca mới phải pass** và **một hành vi cũ phải giữ**. Dạng bài nên xoay vòng qua các tầng: đổi một hằng số nghiệp vụ; thêm một validation trả lỗi mới; đưa thêm một trường từ API lên UI.

1. Trước khi mở file, người học nói đúng hai câu:
   "Tôi sẽ tìm từ [mỏ neo]. Tôi dự kiến sửa ở [tầng] vì [lý do]."
2. Xác nhận người học đang ở **bản sao luyện tập** cùng revision với demo (`git worktree list`, so `git rev-parse HEAD` hai bên). Chưa tách thì dừng bài để tách:
   - Từ thư mục demo: `git worktree add ../<tên-repo>-luyen HEAD`.
   - **Cô lập môi trường:** đọc cấu hình chuỗi kết nối và port để chỉ cho người học cách trỏ bản sao sang DB riêng (thường qua biến môi trường) và tránh trùng port với bản demo. Chưa cô lập được thì chỉ cho chạy test, không chạy app. Bài luyện không thêm migration.
3. Nhắc người học **bấm giờ 15 phút**. Người học tự tìm, sửa, chạy; bạn chỉ chấm diff và kết quả hai ca. Không viết patch hộ.
4. HẾT GIỜ thì chấm phần đã làm, nêu một điểm nghẽn, chuyển bài.
5. Chấm xong để nguyên bài nháp; không restore, reset hay xoá. Mọi câu sau lấy bản demo làm chuẩn. Bài nháp không bao giờ được merge vào nhánh demo.

## G. Framework và stack

Nhận diện stack từ file build. Luôn **neo vào một dòng thật trong repo** thay vì hỏi định nghĩa sách vở: "dòng này làm gì, bỏ nó hoặc đổi thứ tự thì triệu chứng là gì, kiểm bằng cách nào".

Tìm móc ở:
- Điểm khởi động app: thứ tự middleware/filter/interceptor; đăng ký DI và vòng đời đối tượng; job nền lấy DB context ra sao.
- Tầng nhận request: validation tự động, model binding, DTO thay vì entity.
- ORM: tracking, nạp quan hệ, migration; câu SQL gửi thẳng khác lưu qua ORM thế nào, có bị SQL injection không; transaction.
- Xử lý lỗi: exception được đổi thành HTTP status ở đâu.
- Bảo mật: xác thực (JWT/cookie/session), nơi lưu token, CSRF/XSS, hash mật khẩu.
- Client gọi server: lớp gọi API, cách gắn token.
- Kiểu dữ liệu tiền, nguồn thời gian, cấu hình và secrets.
- Các chương/chủ đề môn học mà tài liệu trong repo yêu cầu thể hiện.

## H. Yêu cầu riêng của giảng viên hoặc khách hàng

Lấy danh sách từ tài liệu trong repo (bài giảng phải thể hiện, tiêu chí chấm, ràng buộc của đề). Mỗi mục hỏi theo chuỗi: chỉ chỗ nó nằm trong code/DB → tính tay một ví dụ (đổi số so với ví dụ trong tài liệu) → đánh đổi → phản biện. Không tìm thấy danh sách thì ghi nhóm H là CHƯA XÁC MINH và nêu tài liệu còn thiếu.

## I. Test

- Đọc tên một test, đoán Arrange / Act / Assert trước khi mở file; mở ra rồi tự so.
- Test này chứng minh điều gì và **không** chứng minh điều gì.
- "Xanh giả" là gì, có ví dụ nào trong repo, làm sao biết một test xanh là xanh thật.
- Unit test khác integration test ở repo này thế nào; integration chạy trên DB thật hay giả, đánh đổi ra sao.
- Nếu repo có mutation testing: đổi một toán tử ở một dòng cụ thể thì test nào phải đỏ. Nếu không có: hỏi người học tự nghĩ một đột biến và test nào bắt được nó.

## Thi thử (lệnh THI THỬ)

Mô phỏng buổi bảo vệ thật. Thời lượng nói lấy từ tài liệu trong repo; không có thì hỏi người học.

1. Người học tự bấm giờ và trình bày (gõ hoặc dán dàn ý/bản nói). Bạn im lặng cho tới khi họ báo xong.
2. Chấm bài nói theo ba ý: có giải thích luồng logic hay chỉ kể chức năng; có thể hiện yêu cầu nhóm H; có nêu đánh đổi.
3. Hỏi vặn **5 câu liên tiếp, không gợi ý**, mỗi lượt một câu, ưu tiên mục trong "hỏi lại" và điểm gãy nhóm D. Chấm gộp ở cuối.
