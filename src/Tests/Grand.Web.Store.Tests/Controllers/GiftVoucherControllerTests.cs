using Grand.Business.Core.Interfaces.Catalog.Prices;
using Grand.Business.Core.Interfaces.Checkout.GiftVouchers;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Domain;
using Grand.Domain.Customers;
using Grand.Domain.Directory;
using Grand.Domain.Orders;
using Grand.Infrastructure;
using Grand.Infrastructure.Mapper;
using Grand.Mapping;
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
    public void List_ReturnsView()
    {
        var result = _controller.List();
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
            .Setup(s => s.GetAllGiftVouchers(
                It.IsAny<string>(),
                null,
                null,
                null,
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()))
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
}
