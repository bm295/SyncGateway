# Full Sync TODO

Checklist các hạng mục còn thiếu để hoàn thiện chức năng đồng bộ dữ liệu hai chiều.
Phạm vi không bao gồm production readiness như triển khai, scaling, telemetry,
runbook hoặc hardening vận hành.

## 1. Checkpoint và change feed

- [x] **Tách checkpoint theo client và resource**
  - Cursor token được ràng buộc với `tenantId`, `clientId` và `entityType`.
  - Request khai báo một `entityType`; change push phải khớp và pull chỉ đọc resource đó.
  - Feed phân trang theo change khớp resource nhưng cursor tiến qua entry của resource khác.
  - Test xác nhận hai client/resource có token riêng và từ chối dùng cursor sai scope.
- [x] **Kiểm tra định dạng và phạm vi cursor**
  - Từ chối token sai định dạng/version hoặc token thuộc tenant, client hay resource khác.
  - Client xử lý token như opaque; cursor số cũ phải được reset sang `null`.
- [ ] **Phát hiện cursor hết hiệu lực sau reset/retention**
  - Trả lỗi rõ ràng thay vì trả feed rỗng nếu lịch sử đã bị reset hoặc cursor nằm ngoài retention.
  - Định nghĩa cách client khởi tạo lại sync mà không bỏ sót dữ liệu.
- [ ] **Đồng bộ incremental nhất quán**
  - Đảm bảo mọi thay đổi được công bố đúng thứ tự và không bị bỏ qua khi phân trang.
  - Giữ nguyên tombstone trong feed đủ lâu để client offline vẫn nhận được thao tác xóa.
  - Kiểm thử replay trang và tiếp tục qua nhiều trang khi có thay đổi mới đồng thời.

## 2. Push an toàn khi retry

- [ ] **Thêm idempotency cho mỗi thay đổi được push**
  - Nhận operation/idempotency key ổn định từ client.
  - Retry cùng key không áp dụng thay đổi hoặc tạo feed entry lần thứ hai.
  - Trả kết quả nhất quán khi request trước đã được xử lý.
- [ ] **Xác định ngữ nghĩa cho request push lặp**
  - Quy định cách xử lý cùng request ID với payload khác nhau.
  - Kiểm thử timeout/retry, request trùng và key bị tái sử dụng sai.
- [ ] **Trả kết quả riêng cho từng change**
  - Phân biệt change đã áp dụng, bị conflict, bị từ chối và chưa xử lý.
  - Đảm bảo client biết chính xác change nào cần retry hoặc reconciliation.

## 3. Conflict detection và resolution

- [ ] **Thực hiện kiểm tra version nguyên tử**
  - Thay chuỗi read-then-upsert bằng compare-and-set/conditional write tại store.
  - Xung đột giữa hai push đồng thời không được ghi đè âm thầm.
  - Thêm test cạnh tranh cập nhật cùng entity/version.
- [ ] **Áp dụng conflict policy từ sync plan**
  - Hỗ trợ policy theo resource, bao gồm ít nhất `server_wins` và `client_wins`.
  - Trả conflict và version cuối cùng nhất quán với policy đã áp dụng.
  - Thêm test chứng minh policy của từng resource có hiệu lực.
- [ ] **Định nghĩa conflict cho delete**
  - Kiểm tra version khi xóa, thay vì bỏ qua conflict check dành cho upsert.
  - Quy định kết quả khi server đã cập nhật hoặc xóa entity kể từ version client biết.
  - Thêm test cho delete conflict và retry delete.
- [ ] **Bảo toàn dữ liệu khi có conflict**
  - Trả server snapshot/version đủ để client hòa giải và gửi lại thay đổi nếu cần.
  - Kiểm thử không làm mất dữ liệu client hoặc server khi conflict xảy ra.

## 4. Sync plan và phạm vi dữ liệu

- [ ] **Thực thi resource/operation permissions từ plan**
  - Chỉ nhận resource và operation được bật/cho phép trong plan.
  - Từ chối change không được phép với kết quả có thể xử lý ở client.
  - Thêm test cho resource bị tắt và operation bị cấm.
- [ ] **Áp dụng filter khi pull**
  - Áp dụng global filter và filter theo resource cho dữ liệu outbound.
  - Định nghĩa cách cursor tiến qua các change bị lọc để không phát lại vô hạn hoặc bỏ sót dữ liệu phù hợp.
  - Thêm test cho filter global và từng resource.
- [ ] **Áp dụng giới hạn batch từ plan**
  - Dùng `maxChangesPerRequest` thay vì giới hạn cố định trong engine.
  - Tuân thủ `maxPayloadBytes` cho response/request theo hợp đồng đã chọn.
  - Xử lý một change đơn lẻ lớn hơn giới hạn bằng lỗi rõ ràng hoặc quy tắc đã định.
- [ ] **Thực thi cấu hình plan nhất quán**
  - Dùng direction, TTL/version và cursor policy như hợp đồng có hiệu lực, không chỉ trả metadata.
  - Thêm test cho plan thay đổi version và hành vi client/resource tương ứng.

## 5. Backend và dữ liệu nhiều resource

- [ ] **Kết nối engine với source of truth**
  - Thay adapter in-memory bằng repository/backend adapter thực tế cho entity được hỗ trợ.
  - Đọc outbound từ dữ liệu backend/change feed, không chỉ từ các change client đã gửi.
  - Thêm test tích hợp cho tạo, cập nhật, xóa và pull dữ liệu backend.
- [ ] **Hoàn thiện sync cho nhiều resource**
  - Đảm bảo mỗi resource có mapping, validation, versioning và conflict policy riêng.
  - Không để resource chưa được triển khai bị chấp nhận nhưng không được lưu hoặc đồng bộ đúng.
  - Thêm test end-to-end qua ít nhất hai resource với cursor độc lập.
- [ ] **Đồng bộ thay đổi phát sinh ngoài gateway**
  - Đưa cập nhật từ backend/admin/nguồn khác vào outbound change feed.
  - Thêm test xác nhận client nhận được thay đổi không được tạo từ request push của chính client đó.

## 6. Tính nhất quán của bidirectional sync

- [ ] **Định nghĩa semantics cho một batch hai chiều**
  - Quy định inbound được áp dụng toàn bộ hay có kết quả từng change khi một phần bị lỗi.
  - Đảm bảo outbound cursor không đánh dấu đã xử lý các change mà client chưa áp dụng thành công.
  - Trả kết quả đủ để client retry an toàn sau lỗi một phần hoặc mất kết nối.
- [ ] **Xử lý thay đổi đồng thời trong lúc sync**
  - Đảm bảo response phản ánh thứ tự giữa inbound writes và outbound feed.
  - Kiểm thử cập nhật server đồng thời với bidirectional request và pagination.
- [ ] **Chốt checkpoint phía client sau khi apply**
  - Tài liệu hóa quy trình client chỉ lưu cursor sau khi áp dụng toàn bộ trang thành công.
  - Đảm bảo retry cursor cũ phát lại an toàn và client apply idempotent.
  - Bổ sung kiểm thử luồng lỗi apply ở client rồi retry trang.

## 7. Schema và kiểm thử hành vi

- [ ] **Thêm schema/version negotiation**
  - Nhận biết schema client/server không tương thích và trả hướng xử lý rõ ràng.
  - Quy định tương thích ngược cho field thêm, bỏ hoặc đổi kiểu.
  - Thêm test cho client schema cũ và phiên bản không hỗ trợ.
- [ ] **Bổ sung integration tests cho các luồng full sync**
  - Bao phủ push → pull, nhiều trang, replay, delete tombstone, conflict, retry và thay đổi server-side.
  - Bao phủ nhiều client/resource cùng tenant và tenant isolation.
  - Bao phủ lỗi giữa batch và cập nhật đồng thời.
- [ ] **Ghi nhận hợp đồng đồng bộ**
  - Cập nhật API/README với định dạng cursor, idempotency key, per-change result, conflict và retry semantics.
  - Nêu rõ hành vi khi client offline lâu, cursor hết hiệu lực hoặc schema không tương thích.
