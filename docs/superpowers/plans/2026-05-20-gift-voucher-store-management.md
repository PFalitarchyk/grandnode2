# Gift Voucher Store Management Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add full Gift Voucher CRUD to `Grand.Web.Store` so store managers see and manage only their store's vouchers.

**Architecture:** Follow the MessageTemplate controller pattern — inject `IGiftVoucherService` directly into a new `GiftVoucherController`, filter by `StoreId == CurrentStoreId` in-memory after fetching, auto-assign `StoreId` on create, guard on edit/delete. Views are adapted from the Admin area equivalents.

**Tech Stack:** ASP.NET Core 10 MVC, MSTest + Moq, AutoMapper, Kendo UI grid, MongoDB (via `IGiftVoucherService`)

---

## File Map

**Create:**
- `src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj`
- `src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs`
- `src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs`
- `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/List.cshtml`
- `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Create.cshtml`
- `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Edit.cshtml`
- `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.cshtml`
- `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.TabInfo.cshtml`
- `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.TabHistory.cshtml`

**Modify:**
- `GrandNode.sln` — register new test project (via `dotnet sln add`)

---

## Task 1: Bootstrap the test project

**Files:**
- Create: `src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj`
- Modify: `GrandNode.sln`

- [ ] **Step 1: Create the test project file**

Create `src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj` with this content:

```xml
<Project Sdk="Microsoft.NET.Sdk">

    <Import Project="..\..\Build\Grand.Common.props" />
    <PropertyGroup>
        <IsPackable>false</IsPackable>
    </PropertyGroup>

    <ItemGroup>
        <PackageReference Include="Microsoft.NET.Test.Sdk" />
        <PackageReference Include="Moq" />
        <PackageReference Include="MSTest.TestAdapter" />
        <PackageReference Include="MSTest.TestFramework" />
        <PackageReference Include="coverlet.collector">
            <PrivateAssets>all</PrivateAssets>
            <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
        </PackageReference>
    </ItemGroup>

    <ItemGroup>
        <ProjectReference Include="..\..\Core\Grand.Infrastructure\Grand.Infrastructure.csproj" />
        <ProjectReference Include="..\..\Core\Grand.SharedKernel\Grand.SharedKernel.csproj" />
        <ProjectReference Include="..\..\Web\Grand.Web.AdminShared\Grand.Web.AdminShared.csproj" />
        <ProjectReference Include="..\..\Web\Grand.Web.Store\Grand.Web.Store.csproj" />
    </ItemGroup>
</Project>
```

- [ ] **Step 2: Register the project in the solution**

Run from the repo root:
```
dotnet sln GrandNode.sln add src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj
```

Expected output: `Project ... added to the solution.`

- [ ] **Step 3: Verify the project builds**

```
dotnet build src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj
```

Expected: `Build succeeded.`

- [ ] **Step 4: Commit**

```
git add src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj GrandNode.sln
git commit -m "feat: add Grand.Web.Store.Tests project"
```

---

## Task 2: Test + implement Index, List, and GiftVoucherList actions

**Files:**
- Create: `src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs`
- Create: `src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs`

- [ ] **Step 1: Write the failing tests**

Create `src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs`:

```csharp
using AutoMapper;
using Grand.Business.Core.Interfaces.Catalog.Prices;
using Grand.Business.Core.Interfaces.Checkout.GiftVouchers;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Domain;
using Grand.Domain.Catalog;
using Grand.Domain.Customers;
using Grand.Domain.Directory;
using Grand.Domain.Orders;
using Grand.Infrastructure;
using Grand.Infrastructure.Mapper;
using Grand.Web.AdminShared.Mapper;
using Grand.Web.AdminShared.Models.Orders;
using Grand.Web.Common.DataSource;
using Grand.Web.Store.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace Grand.Web.Store.Tests.Controllers;

[TestClass]
public class GiftVoucherControllerTests
{
    private const string CurrentStoreId = "store1";
    private const string OtherStoreId = "store2";

    private Mock<IGiftVoucherService> _giftVoucherServiceMock;
    private Mock<ICurrencyService> _currencyServiceMock;
    private Mock<IPriceFormatter> _priceFormatterMock;
    private Mock<ITranslationService> _translationServiceMock;
    private Mock<IDateTimeService> _dateTimeServiceMock;
    private Mock<IContextAccessor> _contextAccessorMock;
    private GiftVoucherController _controller;

    [TestInitialize]
    public void SetUp()
    {
        var mapperConfig = new MapperConfiguration(cfg => cfg.AddProfile(new GiftVoucherProfile()));
        AutoMapperConfig.Init(mapperConfig);

        _giftVoucherServiceMock = new Mock<IGiftVoucherService>();
        _currencyServiceMock = new Mock<ICurrencyService>();
        _priceFormatterMock = new Mock<IPriceFormatter>();
        _translationServiceMock = new Mock<ITranslationService>();
        _dateTimeServiceMock = new Mock<IDateTimeService>();
        _contextAccessorMock = new Mock<IContextAccessor>();

        var workContextMock = new Mock<IWorkContext>();
        workContextMock.Setup(w => w.CurrentCustomer)
            .Returns(new Customer { StaffStoreId = CurrentStoreId });
        _contextAccessorMock.Setup(c => c.WorkContext).Returns(workContextMock.Object);

        _translationServiceMock.Setup(t => t.GetResource(It.IsAny<string>())).Returns("");
        _dateTimeServiceMock
            .Setup(d => d.ConvertToUserTime(It.IsAny<DateTime>(), It.IsAny<DateTimeKind>()))
            .Returns((DateTime dt, DateTimeKind _) => dt);

        _controller = new GiftVoucherController(
            _giftVoucherServiceMock.Object,
            _currencyServiceMock.Object,
            _priceFormatterMock.Object,
            _translationServiceMock.Object,
            _dateTimeServiceMock.Object,
            _contextAccessorMock.Object);

        var httpContext = new DefaultHttpContext();
        _controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
    }

    [TestMethod]
    public void Index_RedirectsToList()
    {
        var result = _controller.Index();
        var redirect = result as RedirectToActionResult;
        Assert.IsNotNull(redirect);
        Assert.AreEqual("List", redirect.ActionName);
    }

    [TestMethod]
    public async Task List_ReturnsView()
    {
        var result = await _controller.List();
        Assert.IsInstanceOfType<ViewResult>(result);
    }

    [TestMethod]
    public async Task GiftVoucherList_ReturnsOnlyCurrentStoreVouchers()
    {
        var vouchers = new PagedList<GiftVoucher>(new List<GiftVoucher>
        {
            new() { Id = "v1", StoreId = CurrentStoreId, Amount = 10, CurrencyCode = "USD" },
            new() { Id = "v2", StoreId = OtherStoreId, Amount = 20, CurrencyCode = "USD" }
        }, 0, int.MaxValue);

        _giftVoucherServiceMock
            .Setup(s => s.GetAllGiftVouchers(null, null, null, null, null, null, 0, int.MaxValue))
            .ReturnsAsync(vouchers);

        var currency = new Currency { CurrencyCode = "USD" };
        _currencyServiceMock.Setup(s => s.GetCurrencyByCode("USD")).ReturnsAsync(currency);
        _priceFormatterMock.Setup(p => p.FormatPrice(It.IsAny<double>(), currency)).Returns("$10.00");

        var result = await _controller.GiftVoucherList(
            new DataSourceRequest { Page = 1, PageSize = 10 },
            new GiftVoucherListModel());

        var json = result as JsonResult;
        Assert.IsNotNull(json);
        var data = json.Value as DataSourceResult;
        Assert.IsNotNull(data);
        Assert.AreEqual(1, data.Total);
        var items = (data.Data as IEnumerable<GiftVoucherModel>)?.ToList();
        Assert.IsNotNull(items);
        Assert.AreEqual("v1", items[0].Id);
    }
}
```

- [ ] **Step 2: Run the tests to confirm they fail**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj --filter "ClassName=Grand.Web.Store.Tests.Controllers.GiftVoucherControllerTests" -v n
```

Expected: compilation errors — `GiftVoucherController` does not exist yet.

- [ ] **Step 3: Create the controller skeleton with Index, List, and GiftVoucherList**

Create `src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs`:

```csharp
using Grand.Business.Core.Interfaces.Catalog.Prices;
using Grand.Business.Core.Interfaces.Checkout.GiftVouchers;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Domain.Permissions;
using Grand.Infrastructure;
using Grand.Web.AdminShared.Extensions.Mapping;
using Grand.Web.AdminShared.Models.Orders;
using Grand.Web.Common.DataSource;
using Grand.Web.Common.Filters;
using Grand.Web.Common.Security.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Grand.Web.Store.Controllers;

[PermissionAuthorize(PermissionSystemName.GiftVouchers)]
public class GiftVoucherController(
    IGiftVoucherService giftVoucherService,
    ICurrencyService currencyService,
    IPriceFormatter priceFormatter,
    ITranslationService translationService,
    IDateTimeService dateTimeService,
    IContextAccessor contextAccessor) : BaseStoreController
{
    private string CurrentStoreId => contextAccessor.WorkContext.CurrentCustomer.StaffStoreId;

    public IActionResult Index() => RedirectToAction("List");

    public async Task<IActionResult> List()
    {
        var model = new GiftVoucherListModel();
        model.ActivatedList.Add(new SelectListItem { Value = "", Text = translationService.GetResource("Admin.GiftVouchers.List.Activated.All") });
        model.ActivatedList.Add(new SelectListItem { Value = "1", Text = translationService.GetResource("Admin.GiftVouchers.List.Activated.ActivatedOnly") });
        model.ActivatedList.Add(new SelectListItem { Value = "2", Text = translationService.GetResource("Admin.GiftVouchers.List.Activated.DeactivatedOnly") });
        return View(model);
    }

    [PermissionAuthorizeAction(PermissionActionName.List)]
    [HttpPost]
    public async Task<IActionResult> GiftVoucherList(DataSourceRequest command, GiftVoucherListModel model)
    {
        bool? isActivated = model.ActivatedId switch {
            1 => true,
            2 => false,
            _ => null
        };

        var all = await giftVoucherService.GetAllGiftVouchers(
            isGiftVoucherActivated: isActivated,
            giftVoucherCouponCode: model.CouponCode,
            recipientName: model.RecipientName,
            pageIndex: 0,
            pageSize: int.MaxValue);

        var storeVouchers = all.Where(v => v.StoreId == CurrentStoreId).ToList();

        var items = new List<GiftVoucherModel>();
        foreach (var item in storeVouchers
            .Skip((command.Page - 1) * command.PageSize)
            .Take(command.PageSize))
        {
            var gift = item.ToModel(dateTimeService);
            var currency = await currencyService.GetCurrencyByCode(item.CurrencyCode)
                ?? await currencyService.GetPrimaryStoreCurrency();
            gift.RemainingAmountStr = priceFormatter.FormatPrice(item.GetGiftVoucherRemainingAmount(), currency);
            gift.AmountStr = priceFormatter.FormatPrice(item.Amount, currency);
            gift.CreatedOn = dateTimeService.ConvertToUserTime(item.CreatedOnUtc, DateTimeKind.Utc);
            items.Add(gift);
        }

        return Json(new DataSourceResult { Data = items, Total = storeVouchers.Count });
    }
}
```

- [ ] **Step 4: Run the tests — they should pass now**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj --filter "ClassName=Grand.Web.Store.Tests.Controllers.GiftVoucherControllerTests" -v n
```

Expected: `Index_RedirectsToList`, `List_ReturnsView`, `GiftVoucherList_ReturnsOnlyCurrentStoreVouchers` — all PASS.

- [ ] **Step 5: Commit**

```
git add src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs
git add src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs
git commit -m "feat: add GiftVoucherController List actions with store isolation"
```

---

## Task 3: Test + implement Create GET/POST actions

**Files:**
- Modify: `src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs`
- Modify: `src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs`

- [ ] **Step 1: Add failing tests for Create**

Append these test methods to `GiftVoucherControllerTests`:

```csharp
[TestMethod]
public async Task Create_Get_ReturnsViewWithCurrencies()
{
    _currencyServiceMock
        .Setup(s => s.GetAllCurrencies(false, ""))
        .ReturnsAsync(new List<Currency> { new() { Name = "US Dollar", CurrencyCode = "USD" } });

    var result = await _controller.Create();

    var view = result as ViewResult;
    Assert.IsNotNull(view);
    var model = view.Model as GiftVoucherModel;
    Assert.IsNotNull(model);
    Assert.AreEqual(1, model.AvailableCurrencies.Count);
    Assert.AreEqual("USD", model.AvailableCurrencies[0].Value);
}

[TestMethod]
public async Task Create_Post_ValidModel_SetsStoreIdAndInserts()
{
    var model = new GiftVoucherModel {
        Amount = 50,
        CurrencyCode = "USD",
        Code = "TEST123",
        GiftVoucherTypeId = 0
    };
    GiftVoucher captured = null;
    _giftVoucherServiceMock
        .Setup(s => s.InsertGiftVoucher(It.IsAny<GiftVoucher>()))
        .Callback<GiftVoucher>(v => captured = v)
        .Returns(Task.CompletedTask);
    _currencyServiceMock.Setup(s => s.GetAllCurrencies(false, "")).ReturnsAsync(new List<Currency>());

    var result = await _controller.Create(model, false);

    Assert.IsNotNull(captured);
    Assert.AreEqual(CurrentStoreId, captured.StoreId);
    var redirect = result as RedirectToActionResult;
    Assert.IsNotNull(redirect);
    Assert.AreEqual("List", redirect.ActionName);
}

[TestMethod]
public async Task Create_Post_InvalidModel_ReturnsView()
{
    _controller.ModelState.AddModelError("Amount", "Required");
    _currencyServiceMock.Setup(s => s.GetAllCurrencies(false, "")).ReturnsAsync(new List<Currency>());

    var result = await _controller.Create(new GiftVoucherModel(), false);

    Assert.IsInstanceOfType<ViewResult>(result);
    _giftVoucherServiceMock.Verify(s => s.InsertGiftVoucher(It.IsAny<GiftVoucher>()), Times.Never);
}
```

- [ ] **Step 2: Run the tests to confirm they fail**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj --filter "ClassName=Grand.Web.Store.Tests.Controllers.GiftVoucherControllerTests" -v n
```

Expected: `Create_Get_ReturnsViewWithCurrencies`, `Create_Post_ValidModel_SetsStoreIdAndInserts`, `Create_Post_InvalidModel_ReturnsView` — FAIL (method not found).

- [ ] **Step 3: Add Create actions to the controller**

In `GiftVoucherController.cs`, add after `GiftVoucherList`:

```csharp
[PermissionAuthorizeAction(PermissionActionName.Create)]
public async Task<IActionResult> Create()
{
    var model = new GiftVoucherModel();
    foreach (var currency in await currencyService.GetAllCurrencies())
        model.AvailableCurrencies.Add(new SelectListItem { Text = currency.Name, Value = currency.CurrencyCode });
    return View(model);
}

[PermissionAuthorizeAction(PermissionActionName.Create)]
[HttpPost]
[ArgumentNameFilter(KeyName = "save-continue", Argument = "continueEditing")]
public async Task<IActionResult> Create(GiftVoucherModel model, bool continueEditing)
{
    if (ModelState.IsValid)
    {
        var giftVoucher = model.ToEntity(dateTimeService);
        giftVoucher.StoreId = CurrentStoreId;
        await giftVoucherService.InsertGiftVoucher(giftVoucher);
        Success(translationService.GetResource("Admin.GiftVouchers.Added"));
        return continueEditing
            ? RedirectToAction("Edit", new { id = giftVoucher.Id })
            : RedirectToAction("List");
    }

    foreach (var currency in await currencyService.GetAllCurrencies())
        model.AvailableCurrencies.Add(new SelectListItem { Text = currency.Name, Value = currency.CurrencyCode });
    return View(model);
}
```

- [ ] **Step 4: Run the tests — they should all pass**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj --filter "ClassName=Grand.Web.Store.Tests.Controllers.GiftVoucherControllerTests" -v n
```

Expected: all tests PASS.

- [ ] **Step 5: Commit**

```
git add src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs
git add src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs
git commit -m "feat: add GiftVoucherController Create actions"
```

---

## Task 4: Test + implement Edit GET/POST actions

**Files:**
- Modify: `src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs`
- Modify: `src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs`

- [ ] **Step 1: Add failing tests for Edit**

Append to `GiftVoucherControllerTests`:

```csharp
[TestMethod]
public async Task Edit_Get_WrongStore_RedirectsToList()
{
    var voucher = new GiftVoucher { Id = "v1", StoreId = OtherStoreId };
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);

    var result = await _controller.Edit("v1");

    var redirect = result as RedirectToActionResult;
    Assert.IsNotNull(redirect);
    Assert.AreEqual("List", redirect.ActionName);
}

[TestMethod]
public async Task Edit_Get_NotFound_RedirectsToList()
{
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("missing")).ReturnsAsync((GiftVoucher)null);

    var result = await _controller.Edit("missing");

    var redirect = result as RedirectToActionResult;
    Assert.IsNotNull(redirect);
    Assert.AreEqual("List", redirect.ActionName);
}

[TestMethod]
public async Task Edit_Get_ValidVoucher_ReturnsView()
{
    var voucher = new GiftVoucher {
        Id = "v1", StoreId = CurrentStoreId,
        Amount = 25, CurrencyCode = "USD",
        CreatedOnUtc = DateTime.UtcNow
    };
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);
    var currency = new Currency { CurrencyCode = "USD" };
    _currencyServiceMock.Setup(s => s.GetCurrencyByCode("USD")).ReturnsAsync(currency);
    _currencyServiceMock.Setup(s => s.GetAllCurrencies(false, "")).ReturnsAsync(new List<Currency> { currency });
    _priceFormatterMock.Setup(p => p.FormatPrice(It.IsAny<double>(), currency)).Returns("$25.00");

    var result = await _controller.Edit("v1");

    var view = result as ViewResult;
    Assert.IsNotNull(view);
    var model = view.Model as GiftVoucherModel;
    Assert.IsNotNull(model);
    Assert.AreEqual("v1", model.Id);
}

[TestMethod]
public async Task Edit_Post_WrongStore_RedirectsToList()
{
    var voucher = new GiftVoucher { Id = "v1", StoreId = OtherStoreId };
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);

    var result = await _controller.Edit(new GiftVoucherModel { Id = "v1" }, false);

    var redirect = result as RedirectToActionResult;
    Assert.IsNotNull(redirect);
    Assert.AreEqual("List", redirect.ActionName);
    _giftVoucherServiceMock.Verify(s => s.UpdateGiftVoucher(It.IsAny<GiftVoucher>()), Times.Never);
}

[TestMethod]
public async Task Edit_Post_ValidModel_UpdatesAndRedirects()
{
    var voucher = new GiftVoucher { Id = "v1", StoreId = CurrentStoreId, CurrencyCode = "USD" };
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);
    _giftVoucherServiceMock.Setup(s => s.UpdateGiftVoucher(It.IsAny<GiftVoucher>())).Returns(Task.CompletedTask);
    _currencyServiceMock.Setup(s => s.GetAllCurrencies(false, "")).ReturnsAsync(new List<Currency>());
    var currency = new Currency { CurrencyCode = "USD" };
    _currencyServiceMock.Setup(s => s.GetCurrencyByCode("USD")).ReturnsAsync(currency);

    var result = await _controller.Edit(new GiftVoucherModel { Id = "v1", CurrencyCode = "USD" }, false);

    _giftVoucherServiceMock.Verify(s => s.UpdateGiftVoucher(It.Is<GiftVoucher>(v => v.StoreId == CurrentStoreId)), Times.Once);
    var redirect = result as RedirectToActionResult;
    Assert.IsNotNull(redirect);
    Assert.AreEqual("List", redirect.ActionName);
}
```

- [ ] **Step 2: Run to confirm failure**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj --filter "ClassName=Grand.Web.Store.Tests.Controllers.GiftVoucherControllerTests" -v n
```

Expected: Edit tests FAIL (method not found).

- [ ] **Step 3: Add Edit actions to the controller**

In `GiftVoucherController.cs`, add after `Create` POST:

```csharp
[PermissionAuthorizeAction(PermissionActionName.Preview)]
public async Task<IActionResult> Edit(string id)
{
    var giftVoucher = await giftVoucherService.GetGiftVoucherById(id);
    if (giftVoucher == null || giftVoucher.StoreId != CurrentStoreId)
        return RedirectToAction("List");

    var model = giftVoucher.ToModel(dateTimeService);
    var currency = await currencyService.GetCurrencyByCode(giftVoucher.CurrencyCode)
        ?? await currencyService.GetPrimaryStoreCurrency();
    model.RemainingAmountStr = priceFormatter.FormatPrice(giftVoucher.GetGiftVoucherRemainingAmount(), currency);
    model.AmountStr = priceFormatter.FormatPrice(giftVoucher.Amount, currency);
    model.CreatedOn = dateTimeService.ConvertToUserTime(giftVoucher.CreatedOnUtc, DateTimeKind.Utc);

    foreach (var c in await currencyService.GetAllCurrencies())
        model.AvailableCurrencies.Add(new SelectListItem { Text = c.Name, Value = c.CurrencyCode });

    return View(model);
}

[PermissionAuthorizeAction(PermissionActionName.Edit)]
[HttpPost]
[ArgumentNameFilter(KeyName = "save-continue", Argument = "continueEditing")]
public async Task<IActionResult> Edit(GiftVoucherModel model, bool continueEditing)
{
    var giftVoucher = await giftVoucherService.GetGiftVoucherById(model.Id);
    if (giftVoucher == null || giftVoucher.StoreId != CurrentStoreId)
        return RedirectToAction("List");

    if (ModelState.IsValid)
    {
        giftVoucher = model.ToEntity(giftVoucher, dateTimeService);
        giftVoucher.StoreId = CurrentStoreId;
        await giftVoucherService.UpdateGiftVoucher(giftVoucher);
        Success(translationService.GetResource("Admin.GiftVouchers.Updated"));
        if (continueEditing)
        {
            await SaveSelectedTabIndex();
            return RedirectToAction("Edit", new { id = giftVoucher.Id });
        }
        return RedirectToAction("List");
    }

    var curr = await currencyService.GetCurrencyByCode(giftVoucher.CurrencyCode)
        ?? await currencyService.GetPrimaryStoreCurrency();
    model.RemainingAmountStr = priceFormatter.FormatPrice(giftVoucher.GetGiftVoucherRemainingAmount(), curr);
    model.AmountStr = priceFormatter.FormatPrice(giftVoucher.Amount, curr);

    foreach (var c in await currencyService.GetAllCurrencies())
        model.AvailableCurrencies.Add(new SelectListItem { Text = c.Name, Value = c.CurrencyCode });

    return View(model);
}
```

- [ ] **Step 4: Run the tests — all should pass**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj --filter "ClassName=Grand.Web.Store.Tests.Controllers.GiftVoucherControllerTests" -v n
```

Expected: all tests PASS.

- [ ] **Step 5: Commit**

```
git add src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs
git add src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs
git commit -m "feat: add GiftVoucherController Edit actions with store guard"
```

---

## Task 5: Test + implement Delete, GenerateCouponCode, and UsageHistoryList

**Files:**
- Modify: `src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs`
- Modify: `src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs`

- [ ] **Step 1: Add failing tests**

Append to `GiftVoucherControllerTests`:

```csharp
[TestMethod]
public async Task Delete_WrongStore_RedirectsToList()
{
    var voucher = new GiftVoucher { Id = "v1", StoreId = OtherStoreId };
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);

    var result = await _controller.Delete(new GiftVoucherDeleteModel("v1"));

    var redirect = result as RedirectToActionResult;
    Assert.IsNotNull(redirect);
    Assert.AreEqual("List", redirect.ActionName);
    _giftVoucherServiceMock.Verify(s => s.DeleteGiftVoucher(It.IsAny<GiftVoucher>()), Times.Never);
}

[TestMethod]
public async Task Delete_ValidVoucher_DeletesAndRedirects()
{
    var voucher = new GiftVoucher { Id = "v1", StoreId = CurrentStoreId };
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);
    _giftVoucherServiceMock.Setup(s => s.DeleteGiftVoucher(voucher)).Returns(Task.CompletedTask);

    var result = await _controller.Delete(new GiftVoucherDeleteModel("v1"));

    _giftVoucherServiceMock.Verify(s => s.DeleteGiftVoucher(voucher), Times.Once);
    var redirect = result as RedirectToActionResult;
    Assert.IsNotNull(redirect);
    Assert.AreEqual("List", redirect.ActionName);
}

[TestMethod]
public void GenerateCouponCode_ReturnsCode()
{
    _giftVoucherServiceMock.Setup(s => s.GenerateGiftVoucherCode()).Returns("GV-ABC123");

    var result = _controller.GenerateCouponCode();

    var json = result as JsonResult;
    Assert.IsNotNull(json);
    var value = json.Value;
    var code = value?.GetType().GetProperty("CouponCode")?.GetValue(value) as string;
    Assert.AreEqual("GV-ABC123", code);
}

[TestMethod]
public async Task UsageHistoryList_WrongStore_ReturnsEmptyResult()
{
    var voucher = new GiftVoucher { Id = "v1", StoreId = OtherStoreId };
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);

    var result = await _controller.UsageHistoryList("v1", new DataSourceRequest { Page = 1, PageSize = 10 });

    var json = result as JsonResult;
    Assert.IsNotNull(json);
    var data = json.Value as DataSourceResult;
    Assert.IsNotNull(data);
    Assert.AreEqual(0, data.Total);
}

[TestMethod]
public async Task UsageHistoryList_ValidVoucher_ReturnsPaged()
{
    var history = new GiftVoucherUsageHistory {
        Id = "h1",
        UsedWithOrderId = "order1",
        UsedValue = 5.0,
        CreatedOnUtc = DateTime.UtcNow
    };
    var voucher = new GiftVoucher { Id = "v1", StoreId = CurrentStoreId, CurrencyCode = "USD" };
    voucher.GiftVoucherUsageHistory.Add(history);
    _giftVoucherServiceMock.Setup(s => s.GetGiftVoucherById("v1")).ReturnsAsync(voucher);
    var currency = new Currency { CurrencyCode = "USD" };
    _currencyServiceMock.Setup(s => s.GetCurrencyByCode("USD")).ReturnsAsync(currency);
    _priceFormatterMock.Setup(p => p.FormatPrice(5.0, currency)).Returns("$5.00");

    var result = await _controller.UsageHistoryList("v1", new DataSourceRequest { Page = 1, PageSize = 10 });

    var json = result as JsonResult;
    Assert.IsNotNull(json);
    var data = json.Value as DataSourceResult;
    Assert.IsNotNull(data);
    Assert.AreEqual(1, data.Total);
}
```

- [ ] **Step 2: Run to confirm failure**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj --filter "ClassName=Grand.Web.Store.Tests.Controllers.GiftVoucherControllerTests" -v n
```

Expected: new tests FAIL (methods not found).

- [ ] **Step 3: Add Delete, GenerateCouponCode, UsageHistoryList to the controller**

In `GiftVoucherController.cs`, add after Edit POST:

```csharp
[PermissionAuthorizeAction(PermissionActionName.Delete)]
[HttpPost]
public async Task<IActionResult> Delete(GiftVoucherDeleteModel model)
{
    var giftVoucher = await giftVoucherService.GetGiftVoucherById(model.Id);
    if (giftVoucher == null || giftVoucher.StoreId != CurrentStoreId)
        return RedirectToAction("List");

    await giftVoucherService.DeleteGiftVoucher(giftVoucher);
    Success(translationService.GetResource("Admin.GiftVouchers.Deleted"));
    return RedirectToAction("List");
}

[PermissionAuthorizeAction(PermissionActionName.Edit)]
[HttpPost]
public IActionResult GenerateCouponCode()
{
    return Json(new { CouponCode = giftVoucherService.GenerateGiftVoucherCode() });
}

[PermissionAuthorizeAction(PermissionActionName.Preview)]
[HttpPost]
public async Task<IActionResult> UsageHistoryList(string giftVoucherId, DataSourceRequest command)
{
    var giftVoucher = await giftVoucherService.GetGiftVoucherById(giftVoucherId);
    if (giftVoucher == null || giftVoucher.StoreId != CurrentStoreId)
        return Json(new DataSourceResult { Data = Enumerable.Empty<object>(), Total = 0 });

    var currency = await currencyService.GetCurrencyByCode(giftVoucher.CurrencyCode)
        ?? await currencyService.GetPrimaryStoreCurrency();

    var items = giftVoucher.GiftVoucherUsageHistory
        .OrderByDescending(h => h.CreatedOnUtc)
        .Select(h => new GiftVoucherModel.GiftVoucherUsageHistoryModel {
            Id = h.Id,
            OrderId = h.UsedWithOrderId,
            UsedValue = priceFormatter.FormatPrice(h.UsedValue, currency),
            CreatedOn = dateTimeService.ConvertToUserTime(h.CreatedOnUtc, DateTimeKind.Utc)
        })
        .ToList();

    var paged = items
        .Skip((command.Page - 1) * command.PageSize)
        .Take(command.PageSize);

    return Json(new DataSourceResult { Data = paged, Total = items.Count });
}
```

- [ ] **Step 4: Run all tests — all should pass**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj -v n
```

Expected: all 14 tests PASS.

- [ ] **Step 5: Commit**

```
git add src/Tests/Grand.Web.Store.Tests/Controllers/GiftVoucherControllerTests.cs
git add src/Web/Grand.Web.Store/Controllers/GiftVoucherController.cs
git commit -m "feat: add GiftVoucherController Delete, GenerateCouponCode, UsageHistoryList"
```

---

## Task 6: Create the List view

**Files:**
- Create: `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/List.cshtml`

- [ ] **Step 1: Create the List view**

Create `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/List.cshtml`:

```cshtml
@model GiftVoucherListModel
@inject AdminAreaSettings adminAreaSettings
@{
    ViewBag.Title = Loc["Admin.GiftVouchers"];
    Layout = Constants.LayoutStore;
}

<div class="row">
    <div class="col-md-12">
        <div class="x_panel light form-fit">
            <div class="x_title">
                <div class="caption">
                    <i class="fa fa-gift"></i>
                    @Loc["Admin.GiftVouchers"]
                </div>
                <div class="actions btn-group btn-group-devided">
                    <a href="@Url.Action("Create", new { area = Constants.AreaStore })" class="btn green">
                        <i class="fa fa-plus"></i><span class="d-none d-sm-inline"> @Loc["Admin.Common.AddNew"] </span>
                    </a>
                </div>
            </div>
            <div class="x_content form">
                <div class="form-horizontal">
                    <div class="form-body">
                        <div class="row align-items-end">
                            <div class="col-md-3 col-sm-12 col-12">
                                <div class="form-group mb-0">
                                    <admin-label asp-for="ActivatedId" class="d-flex flex-column align-items-start mw-100 px-0 text-left"/>
                                    <admin-select asp-for="ActivatedId" asp-items="Model.ActivatedList"/>
                                </div>
                            </div>
                            <div class="col-md-3 col-sm-12 col-12">
                                <div class="form-group mb-0">
                                    <admin-label asp-for="CouponCode" class="d-flex flex-column align-items-start mw-100 px-0 text-left"/>
                                    <admin-input asp-for="CouponCode"/>
                                </div>
                            </div>
                            <div class="col-md-3 col-sm-12 col-12">
                                <div class="form-group mb-0">
                                    <admin-label asp-for="RecipientName" class="d-flex flex-column align-items-start mw-100 px-0 text-left"/>
                                    <admin-input asp-for="RecipientName"/>
                                </div>
                            </div>
                            <div class="col-md-3 col-sm-12 col-12 mt-md-0 mt-3">
                                <div class="form-actions">
                                    <button class="btn btn-success filter-submit" id="search-giftvouchers">
                                        <i class="fa fa-search"></i> @Loc["Admin.Common.Search"]
                                    </button>
                                </div>
                            </div>
                        </div>
                    </div>
                </div>
            </div>
            <div class="x_content">
                <div id="giftvouchers-grid"></div>
            </div>
        </div>
    </div>
</div>

<script>
    $(document).ready(function () {
        $("#giftvouchers-grid").kendoGrid({
            dataSource: {
                transport: {
                    read: {
                        url: "@Html.Raw(Url.Action("GiftVoucherList", "GiftVoucher", new { area = Constants.AreaStore }))",
                        type: "POST",
                        dataType: "json",
                        data: additionalData
                    }
                },
                schema: { data: "Data", total: "Total", errors: "Errors" },
                error: function (e) { display_kendoui_grid_error(e); this.cancelChanges(); },
                pageSize: @(adminAreaSettings.DefaultGridPageSize),
                serverPaging: true,
                serverFiltering: true,
                serverSorting: true
            },
            pageable: { refresh: true, pageSizes: [@(adminAreaSettings.GridPageSizes)] },
            scrollable: false,
            columns: [{
                field: "AmountStr",
                title: "@Loc["Admin.GiftVouchers.Fields.Amount"]",
                template: '<a class="k-link" href="Edit/#=Id#">#=AmountStr#</a>',
                width: 100
            }, {
                field: "RemainingAmountStr",
                title: "@Loc["Admin.GiftVouchers.Fields.RemainingAmount"]",
                width: 100
            }, {
                field: "Code",
                title: "@Loc["Admin.GiftVouchers.Fields.Code"]",
                template: '<a class="k-link" href="Edit/#=Id#">#=Code#</a>',
                width: 150
            }, {
                field: "RecipientName",
                title: "@Loc["Admin.GiftVouchers.Fields.RecipientName"]",
                width: 150
            }, {
                field: "IsGiftVoucherActivated",
                title: "@Loc["Admin.GiftVouchers.Fields.IsGiftVoucherActivated"]",
                width: 80,
                headerAttributes: { style: "text-align:center" },
                attributes: { style: "text-align:center" },
                template: '# if(IsGiftVoucherActivated) {# <i class="fa fa-check" style="color:green"></i> #} else {# <i class="fa fa-times" style="color:red"></i> #} #'
            }, {
                field: "CreatedOn",
                title: "@Loc["Admin.GiftVouchers.Fields.CreatedOn"]",
                width: 180,
                type: "date",
                format: "{0:G}"
            }]
        });

        $('#search-giftvouchers').click(function () {
            $('#giftvouchers-grid').data('kendoGrid').dataSource.page(1);
            return false;
        });

        $("#@Html.IdFor(model => model.CouponCode)").keydown(function (e) {
            if (e.keyCode == 13) { $("#search-giftvouchers").click(); return false; }
        });
    });

    function additionalData() {
        var data = {
            ActivatedId: $('#@Html.IdFor(model => model.ActivatedId)').val(),
            CouponCode: $('#@Html.IdFor(model => model.CouponCode)').val(),
            RecipientName: $('#@Html.IdFor(model => model.RecipientName)').val()
        };
        addAntiForgeryToken(data);
        return data;
    }
</script>
```

- [ ] **Step 2: Build the Store project to verify the view compiles**

```
dotnet build src/Web/Grand.Web.Store/Grand.Web.Store.csproj
```

Expected: `Build succeeded.`

- [ ] **Step 3: Commit**

```
git add src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/List.cshtml
git commit -m "feat: add GiftVoucher List view for Store area"
```

---

## Task 7: Create Create/Edit views and partials

**Files:**
- Create: `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Create.cshtml`
- Create: `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Edit.cshtml`
- Create: `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.cshtml`
- Create: `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.TabInfo.cshtml`
- Create: `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.TabHistory.cshtml`

- [ ] **Step 1: Create the Create view**

Create `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Create.cshtml`:

```cshtml
@model GiftVoucherModel
@{
    ViewBag.Title = Loc["Admin.GiftVouchers.AddNew"];
    Layout = Constants.LayoutStore;
}
<form asp-area="@Constants.AreaStore" asp-controller="GiftVoucher" asp-action="Create" method="post">
    <div class="row">
        <div class="col-md-12">
            <div class="x_panel light form-fit">
                <div class="x_title">
                    <div class="caption">
                        <i class="fa fa-gift"></i>
                        @Loc["Admin.GiftVouchers.AddNew"]
                        <small>
                            <i class="fa fa-arrow-circle-left"></i>@Html.ActionLink(Loc["Admin.GiftVouchers.BackToList"], "List")
                        </small>
                    </div>
                    <div class="actions btn-group btn-group-devided">
                        <button class="btn btn-success" type="submit" name="save">
                            <i class="fa fa-check"></i> @Loc["Admin.Common.Save"]
                        </button>
                        <button class="btn btn-success" type="submit" name="save-continue">
                            <i class="fa fa-check-circle"></i> @Loc["Admin.Common.SaveContinue"]
                        </button>
                    </div>
                </div>
                <div class="x_content form">
                    <partial name="Partials/CreateOrUpdate" model="Model"/>
                </div>
            </div>
        </div>
    </div>
</form>
```

- [ ] **Step 2: Create the Edit view**

Create `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Edit.cshtml`:

```cshtml
@model GiftVoucherModel
@{
    ViewBag.Title = Loc["Admin.GiftVouchers.EditGiftVoucherDetails"];
    Layout = Constants.LayoutStore;
}
<form asp-area="@Constants.AreaStore" asp-controller="GiftVoucher" asp-action="Edit" method="post">
    <div class="row">
        <div class="col-md-12">
            <div class="x_panel light form-fit">
                <div class="x_title">
                    <div class="caption">
                        <i class="fa fa-gift"></i>
                        @Loc["Admin.GiftVouchers.EditGiftVoucherDetails"]
                        <small>
                            <i class="fa fa-arrow-circle-left"></i>@Html.ActionLink(Loc["Admin.GiftVouchers.BackToList"], "List")
                        </small>
                    </div>
                    <div class="actions btn-group btn-group-devided">
                        <button class="btn btn-success" type="submit" name="save">
                            <i class="fa fa-check"></i> @Loc["Admin.Common.Save"]
                        </button>
                        <button class="btn btn-success" type="submit" name="save-continue">
                            <i class="fa fa-check-circle"></i> @Loc["Admin.Common.SaveContinue"]
                        </button>
                        <span id="giftvoucher-delete" class="btn red">
                            <i class="fa fa-trash-o"></i> @Loc["Admin.Common.Delete"]
                        </span>
                    </div>
                </div>
                <div class="x_content form">
                    <partial name="Partials/CreateOrUpdate" model="Model"/>
                </div>
            </div>
        </div>
    </div>
</form>
<admin-delete-confirmation button-id="giftvoucher-delete"/>
```

- [ ] **Step 3: Create the CreateOrUpdate tab switcher partial**

Create `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.cshtml`:

```cshtml
@model GiftVoucherModel
@if (string.IsNullOrEmpty(Model.Id))
{
    <partial name="Partials/CreateOrUpdate.TabInfo" model="Model"/>
}
else
{
    <admin-tabstrip name="giftvoucher-edit-tabs">
        <items>
            <tabstrip-item text="@Loc["Admin.GiftVouchers.Info"]" tab-index="0">
                <content>
                    <partial name="Partials/CreateOrUpdate.TabInfo" model="Model"/>
                </content>
            </tabstrip-item>
            <tabstrip-item text="@Loc["Admin.GiftVouchers.UsageHistory"]" tab-index="1">
                <content>
                    <partial name="Partials/CreateOrUpdate.TabHistory" model="Model"/>
                </content>
            </tabstrip-item>
        </items>
    </admin-tabstrip>
}
```

- [ ] **Step 4: Create the TabInfo partial**

Create `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.TabInfo.cshtml`:

```cshtml
@model GiftVoucherModel
<script>
    $(document).ready(function () {
        $("#@Html.IdFor(model => model.GiftVoucherTypeId)").change(toggleGiftVoucherType);
        toggleGiftVoucherType();
    });

    function toggleGiftVoucherType() {
        var typeId = $("#@Html.IdFor(model => model.GiftVoucherTypeId)").val();
        if (typeId == @(((int)GiftVoucherType.Virtual).ToString())) {
            $('#pnlRecipientEmail').show();
            $('#pnlSenderEmail').show();
        } else {
            $('#pnlRecipientEmail').hide();
            $('#pnlSenderEmail').hide();
        }
    }
</script>
<div class="form-horizontal">
    <div class="form-body">
        <div class="form-group">
            <admin-label asp-for="GiftVoucherTypeId"/>
            <div class="col-md-9 col-sm-9">
                <admin-select asp-for="GiftVoucherTypeId" asp-items="EnumTranslationService.ToSelectList((GiftVoucherType)Model.GiftVoucherTypeId)"/>
                <span asp-validation-for="GiftVoucherTypeId"></span>
            </div>
        </div>
        <div class="form-group">
            <admin-label asp-for="Amount"/>
            <div class="col-md-9 col-sm-9">
                <admin-input asp-for="Amount"/>
                @if (!string.IsNullOrEmpty(Model.Id))
                {
                    <text>[@Model.CurrencyCode]</text>
                }
                <span asp-validation-for="Amount"></span>
            </div>
        </div>
        @if (string.IsNullOrEmpty(Model.Id))
        {
            <div class="form-group">
                <admin-label asp-for="CurrencyCode"/>
                <div class="col-md-9 col-sm-9">
                    <admin-select asp-for="CurrencyCode" asp-items="Model.AvailableCurrencies"/>
                    <span asp-validation-for="CurrencyCode"></span>
                </div>
            </div>
        }
        @if (!string.IsNullOrEmpty(Model.Id))
        {
            <div class="form-group">
                <admin-label asp-for="RemainingAmountStr"/>
                <div class="col-md-9 col-sm-9">
                    <label class="control-label">@Model.RemainingAmountStr</label>
                </div>
            </div>
        }
        <div class="form-group">
            <admin-label asp-for="IsGiftVoucherActivated"/>
            <div class="col-md-9 col-sm-9">
                <label class="mt-checkbox mt-checkbox-outline control control-checkbox">
                    <admin-input asp-for="IsGiftVoucherActivated"/>
                    <div class="control__indicator"></div>
                </label>
            </div>
        </div>
        <div class="form-group">
            <admin-label asp-for="Code"/>
            <div class="col-md-4 col-sm-6">
                <div class="input-group">
                    <div class="input-group-control">
                        <admin-input asp-for="Code"/>
                    </div>
                    <div class="input-group-append">
                        <input type="button" id="generateCouponCode" class="btn default" value="@Loc["Admin.GiftVouchers.Fields.Code.Generate"]"/>
                    </div>
                </div>
                <span asp-validation-for="Code"></span>
                <script>
                    $('#generateCouponCode').click(function () {
                        var postData = {};
                        addAntiForgeryToken(postData);
                        $.ajax({
                            cache: false, type: "POST",
                            url: "@(Url.Action("GenerateCouponCode", "GiftVoucher", new { area = Constants.AreaStore }))",
                            data: postData,
                            success: function (data) { $('#@Html.IdFor(model => model.Code)').val(data.CouponCode); },
                            error: function () { alert('Failed to generate code.'); }
                        });
                    });
                </script>
            </div>
        </div>
        <div class="form-group">
            <admin-label asp-for="RecipientName"/>
            <div class="col-md-9 col-sm-9">
                <admin-input asp-for="RecipientName"/>
                <span asp-validation-for="RecipientName"></span>
            </div>
        </div>
        <div class="form-group" id="pnlRecipientEmail">
            <admin-label asp-for="RecipientEmail"/>
            <div class="col-md-9 col-sm-9">
                <admin-input asp-for="RecipientEmail"/>
                <span asp-validation-for="RecipientEmail"></span>
            </div>
        </div>
        <div class="form-group">
            <admin-label asp-for="SenderName"/>
            <div class="col-md-9 col-sm-9">
                <admin-input asp-for="SenderName"/>
                <span asp-validation-for="SenderName"></span>
            </div>
        </div>
        <div class="form-group" id="pnlSenderEmail">
            <admin-label asp-for="SenderEmail"/>
            <div class="col-md-9 col-sm-9">
                <admin-input asp-for="SenderEmail"/>
                <span asp-validation-for="SenderEmail"></span>
            </div>
        </div>
        <div class="form-group">
            <admin-label asp-for="Message"/>
            <div class="col-md-9 col-sm-9">
                <admin-textarea asp-for="Message"></admin-textarea>
            </div>
        </div>
        <div class="form-group">
            <admin-label asp-for="ValidTo"/>
            <div class="col-md-9 col-sm-9">
                <admin-input asp-for="ValidTo"/>
            </div>
        </div>
        @if (!string.IsNullOrEmpty(Model.Id))
        {
            <div class="form-group">
                <admin-label asp-for="CreatedOn"/>
                <div class="col-md-9 col-sm-9">
                    <label class="control-label">@Model.CreatedOn</label>
                </div>
            </div>
        }
    </div>
</div>
```

- [ ] **Step 5: Create the TabHistory partial**

Create `src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/Partials/CreateOrUpdate.TabHistory.cshtml`:

```cshtml
@model GiftVoucherModel
@inject AdminAreaSettings adminAreaSettings
@{
    <div id="usagehistory-grid"></div>
    <script>
        $(document).ready(function () {
            $("#usagehistory-grid").kendoGrid({
                dataSource: {
                    transport: {
                        read: {
                            url: "@Html.Raw(Url.Action("UsageHistoryList", "GiftVoucher", new { giftVoucherId = Model.Id, area = Constants.AreaStore }))",
                            type: "POST",
                            dataType: "json",
                            data: addAntiForgeryToken
                        }
                    },
                    schema: { data: "Data", total: "Total", errors: "Errors" },
                    error: function (e) { display_kendoui_grid_error(e); this.cancelChanges(); },
                    pageSize: @(adminAreaSettings.DefaultGridPageSize),
                    serverPaging: true,
                    serverFiltering: true,
                    serverSorting: true
                },
                pageable: { refresh: true, pageSizes: [@(adminAreaSettings.GridPageSizes)] },
                scrollable: false,
                columns: [{
                    field: "CreatedOn",
                    title: "@Loc["Admin.GiftVouchers.History.CreatedOn"]",
                    width: 200,
                    type: "date",
                    format: "{0:G}"
                }, {
                    field: "OrderId",
                    title: "@Loc["Admin.GiftVouchers.History.Order"]",
                    width: 200,
                    template: '<a href="@Url.Action("Edit", "Order", new { area = Constants.AreaStore })/#=OrderId#" class="k-button"><span class="k-icon k-i-eye"></span>&nbsp;@Loc["Admin.Common.View"] #=OrderId#</a>'
                }, {
                    field: "UsedValue",
                    title: "@Loc["Admin.GiftVouchers.History.UsedValue"]",
                    width: 200
                }]
            });
        });
    </script>
}
```

- [ ] **Step 6: Build to verify all views compile**

```
dotnet build src/Web/Grand.Web.Store/Grand.Web.Store.csproj
```

Expected: `Build succeeded.`

- [ ] **Step 7: Run the full test suite one final time**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj -v n
```

Expected: all tests PASS.

- [ ] **Step 8: Commit**

```
git add src/Web/Grand.Web.Store/Areas/Store/Views/GiftVoucher/
git commit -m "feat: add GiftVoucher Create, Edit, and partial views for Store area"
```

---

## Final verification

- [ ] **Run the full solution build**

```
dotnet build GrandNode.sln
```

Expected: `Build succeeded.`

- [ ] **Run all Store tests**

```
dotnet test src/Tests/Grand.Web.Store.Tests/Grand.Web.Store.Tests.csproj -v n
```

Expected: 14 tests, all PASS.
