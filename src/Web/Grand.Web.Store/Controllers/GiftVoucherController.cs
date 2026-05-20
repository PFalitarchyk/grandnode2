using Grand.Business.Core.Interfaces.Catalog.Prices;
using Grand.Business.Core.Interfaces.Checkout.GiftVouchers;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Domain.Orders;
using Grand.Domain.Permissions;
using Grand.Infrastructure;
using Grand.Web.AdminShared.Extensions.Mapping;
using Grand.Web.AdminShared.Models.Orders;
using Grand.Web.Common.DataSource;
using Grand.Web.Common.Filters;
using Grand.Web.Common.Security.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Linq;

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

    [PermissionAuthorizeAction(PermissionActionName.List)]
    public IActionResult List()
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
            purchasedWithOrderItemId: null,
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
}
