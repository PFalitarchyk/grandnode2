# Gift Voucher Management — Grand.Web.Store

**Date:** 2026-05-20  
**Feature:** Gift Voucher CRUD in the Store management area  
**Approach:** A — Direct service in controller (mirrors MessageTemplate pattern)

---

## Overview

Add full Gift Voucher CRUD to `Grand.Web.Store` so store managers can create, edit, delete, and list gift vouchers scoped strictly to their store. A store manager sees only vouchers where `GiftVoucher.StoreId` matches their `StaffStoreId`; newly created vouchers are auto-assigned to that store.

---

## Architecture & Components

| Component | Location |
|---|---|
| `GiftVoucherController` | `src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs` |
| `List.cshtml` | `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/List.cshtml` |
| `Create.cshtml` | `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Create.cshtml` |
| `Edit.cshtml` | `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Edit.cshtml` |
| `Partials/` | `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/` |
| `GiftVoucherControllerTests` | `src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs` |

**Dependencies injected into controller:**
- `IGiftVoucherService`
- `ICurrencyService`
- `IPriceFormatter`
- `ITranslationService`
- `IDateTimeService`
- `IContextAccessor`

**Permission:** `[PermissionAuthorize(PermissionSystemName.GiftVouchers)]` — existing permission, no new entries needed.

**Store isolation property:**
```csharp
private string CurrentStoreId => contextAccessor.WorkContext.CurrentCustomer.StaffStoreId;
```

**Store isolation rules:**
- **List:** fetch all vouchers via `IGiftVoucherService.GetAllGiftVouchers`, filter in memory with `.Where(v => v.StoreId == CurrentStoreId)`
- **Create:** set `giftVoucher.StoreId = CurrentStoreId` before calling `InsertGiftVoucher`
- **Edit / Delete:** guard — if `giftVoucher.StoreId != CurrentStoreId`, redirect to List immediately

**Model reuse:** `GiftVoucherModel`, `GiftVoucherListModel`, `GiftVoucherDeleteModel`, `GiftVoucherNotifyRecipient` from `Grand.Web.AdminShared.Models.Orders` are reused as-is. The `AvailableStores` dropdown field on `GiftVoucherListModel` is not rendered in Store views (store is implicit).

---

## Data Flow & Actions

| Action | HTTP | Behavior |
|---|---|---|
| `Index` | GET | Redirect to List |
| `List` | GET | Render list view |
| `GiftVoucherList` | POST | Fetch all → filter by `StoreId` → page → return JSON grid |
| `Create` | GET | Prepare empty model with currency dropdown → return view |
| `Create` | POST | Validate → set `StoreId = CurrentStoreId` → `InsertGiftVoucher` → redirect |
| `Edit` | GET | Load by id → guard `StoreId` → fill model (remaining amount, currency) → return view |
| `Edit` | POST | Load by id → guard `StoreId` → validate → `UpdateGiftVoucher` → redirect |
| `Delete` | POST | Load by id → guard `StoreId` → `DeleteGiftVoucher` → redirect to List |
| `GenerateCouponCode` | POST | Return `{ CouponCode: giftVoucherService.GenerateGiftVoucherCode() }` |
| `UsageHistoryList` | POST | Load voucher → guard `StoreId` → return paged usage history JSON |

---

## Views

Views are adapted from the Admin equivalents (`src/Web/Grand.Web.Admin/Areas/Admin/Views/GiftVoucher/`), with the following differences:
- No store selector dropdown on List or Create/Edit forms (store is always the current store)
- Area routing uses `Store` instead of `Admin`
- Nav breadcrumbs reference the Store area

Partials (`CreateOrUpdate.TabInfo.cshtml`, `CreateOrUpdate.TabHistory.cshtml`) are created fresh in the Store area to avoid cross-area partial references.

---

## Testing

**Project:** `src/Tests/Grand.Web.Store.Tests/` (new MSTest project, same conventions as `Grand.Web.Admin.Tests`)  
**Test class:** `GiftVoucherControllerTests`  
**Approach:** All service dependencies mocked with Moq; no MongoDB required.

| Test | What it verifies |
|---|---|
| `List_ReturnsView` | GET List returns the list view |
| `GiftVoucherList_ReturnsOnlyCurrentStoreVouchers` | POST list filters out vouchers with a different `StoreId` |
| `Create_Get_ReturnsViewWithModel` | GET Create returns a model with currency options populated |
| `Create_Post_SetsStoreIdAndInserts` | POST Create assigns `StoreId = CurrentStoreId` before calling `InsertGiftVoucher` |
| `Edit_Get_WrongStore_RedirectsToList` | Accessing a voucher from another store redirects to List |
| `Edit_Post_WrongStore_RedirectsToList` | Posting an edit for a foreign-store voucher is blocked |
| `Delete_WrongStore_RedirectsToList` | Delete for a foreign-store voucher is blocked |
| `Delete_ValidVoucher_CallsDeleteAndRedirects` | Valid delete calls service and redirects to List |
| `GenerateCouponCode_ReturnsCode` | Returns JSON with a generated coupon code |

---

## Out of Scope

- Modifying `IGiftVoucherService.GetAllGiftVouchers` to accept a `storeId` parameter
- Sending recipient notification emails from the Store area (NotifyRecipient is Admin-only)
- Any changes to Admin area Gift Voucher functionality
