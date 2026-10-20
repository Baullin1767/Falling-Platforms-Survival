mergeInto(LibraryManager.library, {
    FPS_Authorize: function () {
        Promise.resolve().then(function () { return OpenAuthDialog(); }).then(function () {
            SendMessage('YG Foundation', 'AuthorizationClosed', 'completed');
        }).catch(function () {
            SendMessage('YG Foundation', 'AuthorizationClosed', 'failed');
        });
    },
    FPS_CloudLoadState: function () {
        return typeof fpsCloudLoadState === 'number' ? fpsCloudLoadState : 0;
    }
});
