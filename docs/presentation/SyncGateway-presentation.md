# SyncGateway

Snapshot: `42af0997df0706e0cfbf4b50cec29d17711513ba`

## 1. SyncGateway

Kiến trúc và cơ chế đồng bộ dữ liệu

- Middleware tập trung giữa client và backend
- MVP ASP.NET Core với lưu trữ trong bộ nhớ
- Phân tích mã nguồn master tại 42af099 · 27/11/2026

Nguồn:
- [README.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/README.md)

## 2. Bài toán và phạm vi

Một điểm vào đồng bộ cho nhiều client

- Client gửi thay đổi cục bộ và nhận thay đổi từ server.
- Gateway che giấu chi tiết tích hợp backend qua các application port.
- MVP hỗ trợ Push, Pull và BiDirectional. Backend bền vững thuộc lộ trình tiếp theo.

Nguồn:
- [docs/SYNC_GATEWAY_PROJECT_PLAN.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/docs/SYNC_GATEWAY_PROJECT_PLAN.md)
- [README.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/README.md)

## 3. Kiến trúc đang chạy

API điều phối qua các port của Application

- API: hợp đồng HTTP, xác thực, validation và mapping.
- Application: ISyncEngine, ISyncChangeStore, ISyncPlanProvider.
- Domain: SyncChange, Order và các enum độc lập hạ tầng.
- Infrastructure: engine, change store và plan provider trong bộ nhớ.

Nguồn:
- [src/SyncGateway.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs)
- [src/SyncGateway.Api/Program.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Api/Program.cs)

## 4. Luồng đồng bộ

Client lấy plan rồi thực hiện sync

- 1. GET /api/sync-plan/{tenantId}/{clientId} trả metadata.
- 2. Client chọn changes, direction và lịch chạy theo plan.
- 3. POST /api/sync/{tenantId}/{clientId} với entityType, qua API key và validation.
- 4. Engine áp dụng inbound rồi đọc outbound khi direction cho phép.

Nguồn:
- [src/SyncGateway.Api/Endpoints/SyncEndpoints.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Api/Endpoints/SyncEndpoints.cs)
- [src/SyncGateway.Api/Endpoints/SyncPlanEndpoints.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Api/Endpoints/SyncPlanEndpoints.cs)
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs)

## 5. Ba chế độ đồng bộ

Direction quyết định chiều dữ liệu

- Push: ghi changes hợp lệ, trả outbound rỗng và giữ cursor đầu vào.
- Pull: chỉ đọc change log sau cursor, tối đa 200 entries.
- BiDirectional: xử lý inbound trước, sau đó trả change log.
- Response gồm appliedChanges, outboundChanges, conflicts và nextCursor.

Nguồn:
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs)
- [src/SyncGateway.Application/Sync/SyncCommand.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Application/Sync/SyncCommand.cs)

## 6. Cursor và change log

Checkpoint đánh dấu phần client đã áp dụng

- Null cursor bắt đầu ở sequence 0. Cursor token thuộc tenant, client và entityType; client lưu riêng từng cursor.
- Log giữ cả nhiều lần cập nhật cùng entity và delete tombstone.
- nextCursor là token opaque; feed chỉ trả change của entityType và tiến qua các entry không khớp filter.
- Client chỉ lưu checkpoint sau khi áp dụng toàn bộ trang thành công.

Nguồn:
- [README.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/README.md)
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncChangeStore.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncChangeStore.cs)

## 7. Ví dụ phân trang

500 changes của cùng resource tạo ba trang có dữ liệu

- Lần 1: cursor null, nhận 200 entries, nextCursor là token.
- Lần 2: gửi token trước, nhận 200 entries và token tiếp theo.
- Lần 3: gửi token tiếp theo, nhận 100 entries.
- Lần 4: gửi token cuối, trang rỗng. Retry cursor cũ phát lại trang.

Nguồn:
- [tests/SyncGateway.Tests/Sync/InMemorySyncEngineTests.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/tests/SyncGateway.Tests/Sync/InMemorySyncEngineTests.cs)

## 8. Thứ tự công bố thay đổi

Một lock theo tenant bảo vệ state và log

- Trong cùng lock: tăng sequence, cập nhật state và thêm log entry.
- Reader không vượt qua một sequence còn chờ công bố.
- Adapter DB cần bảo đảm atomic write và thứ tự công bố tương đương.
- Lock này không bao trùm bước kiểm tra version của engine.

Nguồn:
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncChangeStore.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncChangeStore.cs)
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs)
- [README.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/README.md)

## 9. Xử lý xung đột hiện tại

Upsert khác version trả server_wins

- Entity đã tồn tại và version khác: engine bỏ qua upsert, trả conflict.
- Version giống vẫn ghi lại. Engine chưa tự sinh version mới.
- Delete không đi qua điều kiện conflict của upsert.
- Get và Upsert tách rời nên chưa có compare-and-set nguyên tử.

Nguồn:
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs)
- [tests/SyncGateway.Tests/Sync/InMemorySyncEngineTests.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/tests/SyncGateway.Tests/Sync/InMemorySyncEngineTests.cs)

## 10. Plan và hành vi thực thi

Metadata chưa trở thành chính sách bắt buộc

- Plan mẫu có order, note, interval, batch size, filter và conflict policy.
- Engine đang dùng cố định server_wins và giới hạn pull 200 entries.
- Engine chưa áp dụng filter, policy riêng cho note hoặc giới hạn byte từ plan.
- OrderSyncEngine là adapter riêng, chưa được đăng ký làm engine mặc định.

Nguồn:
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncPlanProvider.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncPlanProvider.cs)
- [src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/InMemorySyncEngine.cs)
- [src/SyncGateway.Infrastructure/Sync/OrderSyncEngine.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/Sync/OrderSyncEngine.cs)
- [src/SyncGateway.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs)

## 11. Bảo mật và kiểm thử

API key bảo vệ API, test kiểm tra hành vi lõi

- Middleware kiểm tra X-Api-Key, riêng /health đi qua không cần key.
- Chưa có ràng buộc danh tính với tenantId và clientId trên URL.
- Test hiện có: tenant isolation, conflict, paging, replay và concurrent writes.
- Có test dependency direction, validation và response mapping. Chưa có số liệu coverage trong phân tích này.

Nguồn:
- [src/SyncGateway.Api/Security/ApiKeyMiddleware.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/src/SyncGateway.Api/Security/ApiKeyMiddleware.cs)
- [tests/SyncGateway.Tests/Architecture/DependencyDirectionTests.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/tests/SyncGateway.Tests/Architecture/DependencyDirectionTests.cs)
- [tests/SyncGateway.Tests/Sync/InMemorySyncEngineTests.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/tests/SyncGateway.Tests/Sync/InMemorySyncEngineTests.cs)
- [tests/SyncGateway.Tests/Sync/InMemorySyncChangeStoreTests.cs](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/tests/SyncGateway.Tests/Sync/InMemorySyncChangeStoreTests.cs)

## 12. Các bước tiếp theo

Đề xuất ưu tiên trước production

- P1: lưu state và log bền vững, thiết kế reset/retention cho cursor.
- P1: cập nhật version nguyên tử, idempotency cho retry và phân quyền tenant.
- P2: thực thi plan ở server, tích hợp backend và bổ sung integration tests.
- P2: queue/retry, telemetry và đo p95 bằng tải thực tế.

Nguồn:
- [docs/SYNC_GATEWAY_PROJECT_PLAN.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/docs/SYNC_GATEWAY_PROJECT_PLAN.md)
- [README.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/README.md)

## 13. Chạy thử và nguồn tham chiếu

Điểm bắt đầu cho người phát triển

- Chạy API: dotnet run --project src/SyncGateway.Api/SyncGateway.Api.csproj
- Chạy test: dotnet test SyncGateway.sln
- Demo: push một change, pull từ cursor null, rồi pull bằng nextCursor.
- Nguồn theo từng slide nằm trong speaker notes. Nội dung phản ánh snapshot 42af099.

Nguồn:
- [README.md](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/README.md)
- [SyncGateway.sln](https://github.com/bm295/SyncGateway/blob/42af0997df0706e0cfbf4b50cec29d17711513ba/SyncGateway.sln)