# ghlearning-cqrs-sample

[![.NET](https://github.com/gordon-hung/ghlearning-cqrs-sample/actions/workflows/dotnet.yml/badge.svg)](https://github.com/gordon-hung/ghlearning-cqrs-sample/actions/workflows/dotnet.yml) [![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/gordon-hung/ghlearning-cqrs-sample) [![codecov](https://codecov.io/gh/gordon-hung/ghlearning-cqrs-sample/graph/badge.svg?token=7GU2vKU1sT)](https://codecov.io/gh/gordon-hung/ghlearning-cqrs-sample)

[English](README.md) | **繁體中文**

## CQRS 架構概述

本專案採用 **CQRS** 模式，將讀取（Query）與寫入（Command）操作分離，提供清楚的職責劃分與更好的可維護性。

CQRS **不使用 MediatR** 實作：應用層自行定義 `ICommand` / `IQuery` 抽象與處理器，透過 **Scrutor** 掃描組件註冊處理器，橫切關注點則以 **decorator** 加入（`LoggingDecorator`、`TracingCommandHandler`、`TracingQueryHandler`）。

## 架構層級

**應用層**（`GHLearning.CQRSSample.Application`）
- Command 與 Query 處理器
- 業務邏輯與驗證規則
- 記錄與追蹤 decorator；以依賴注入管理外部服務

**核心層**（`GHLearning.CQRSSample.Core`）
- `IUserRepository`、`UserInfo`、`UserStatus` 與參數模型

**基礎設施層**（`GHLearning.CQRSSample.Infrastructure`）
- 以 Entity Framework Core 搭配 **MongoDB** provider 存取資料（`EasyDbContext`）
- Repository 實作與 Correlation ID provider

**Web API 層**（`GHLearning.CQRSSample.WebApi`）
- RESTful 端點
- 請求／回應模型轉換與 HTTP 路由

## Command 與 Query

| 用例 | 類型 | 端點 |
|---|---|---|
| `Users/Create` | Command | `POST /api/Users` |
| `Users/GetByUsername` | Query | `GET /api/Users/{username}` |
| `Users/UpdateByPassword` | Command | `PATCH /api/Users/{username}/Password` |
| `Users/UpdateByStatusDelete` | Command | `DELETE /api/Users/{username}` |

### 帳號名稱

- 建立使用者時，帳號名稱已被使用會回傳 **409 Conflict**。
- 刪除只會標記使用者，因此刪除過的帳號名稱可以重新註冊。
- `username` 上有一個排除已刪除使用者的唯一索引（`ux_users_username_not_deleted`），同時送出的重複帳號也會被擋下。索引在應用程式啟動時建立；如果集合中已有重複的帳號名稱，索引會建立失敗，此時會記錄錯誤且應用程式繼續執行，請清理重複資料後重新啟動。

### 範例：更新使用者密碼

`UpdateUserByPasswordCommandHandler` 展示典型的寫入流程：

1. 驗證使用者
2. 密碼雜湊（BCrypt）
3. 透過 `IUserRepository` 更新資料庫

## 技術堆疊

- .NET 11 / ASP.NET Core Web API，Scalar API 文件（`/scalar/v1`）
- EF Core + MongoDB（`MongoDB.EntityFrameworkCore`）、BCrypt、FluentValidation、Scrutor
- OpenTelemetry、Serilog（Seq）、Sentry
- xUnit + NSubstitute；CI 含程式碼覆蓋率（Codecov）與 JUnit 測試報告

## 快速開始

需求：[.NET 11 SDK](https://dotnet.microsoft.com/download) 與 MongoDB（連線字串見 `appsettings.json` 的 `ConnectionStrings:MongoDb`）。

```bash
docker run -d --name mongo -p 27017:27017 -e MONGO_INITDB_ROOT_USERNAME=root -e MONGO_INITDB_ROOT_PASSWORD=1qaz2wsx mongo
dotnet restore
dotnet build
dotnet test
dotnet run --project src/GHLearning.CQRSSample.WebApi
```

## 架構優勢

1. **職責分離**：Command 與 Query 各自獨立演進。
2. **可測試性**：依賴注入與介面抽象讓處理器容易測試。
3. **擴展性**：模組化設計方便新增功能。
4. **可觀測性**：decorator 為每個處理器加上記錄與追蹤；CI 流程確保程式碼品質。

## 給 AI agent

儲存庫慣例與指令請見 [AGENTS.md](AGENTS.md)。
