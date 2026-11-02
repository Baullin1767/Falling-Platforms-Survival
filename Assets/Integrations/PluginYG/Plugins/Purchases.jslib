mergeInto(LibraryManager.library, {
    FPS_PurchasesContext: function(json) { FPSPurchases.setContext(UTF8ToString(json)); },
    FPS_PurchasesRequest: function(json) { FPSPurchases.request(UTF8ToString(json)); }
});
