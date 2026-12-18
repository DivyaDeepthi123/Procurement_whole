// Swagger UI only (/swagger): show the endpoints of the logged-in user's role.
// The server builds /swagger/v1/swagger.json for the token it receives (see Api/SwaggerSetup.cs).
// This script:
//   - sends the saved token when the page loads that document,
//   - after a successful login or password change, saves the new token (like the Authorize button),
//   - loads the endpoint list again whenever the saved token changes (login, Authorize, Logout),
//     so it always matches the current user. The page itself is not reloaded.
(function () {
    "use strict";

    var STORAGE_KEY = "authorized";   // where Swagger UI keeps the token (persistAuthorization)
    var SCHEME = "Bearer";            // name of the security scheme in SwaggerSetup.cs
    var TOKEN_ENDPOINTS = /\/api\/(auth\/login|account\/change-password)$/i;

    function savedToken() {
        try {
            var saved = JSON.parse(window.localStorage.getItem(STORAGE_KEY) || "{}");
            return (saved[SCHEME] && saved[SCHEME].value) || null;
        } catch (e) {
            return null;
        }
    }

    // The token the current endpoint list was built for.
    var loadedToken = savedToken();

    function pathOf(url) {
        try { return new URL(url, window.location.href).pathname; } catch (e) { return ""; }
    }

    window.swaggerRoleFilter = {
        onRequest: function (request) {
            if (/\/swagger\.json$/i.test(pathOf(request.url))) {
                var token = savedToken();
                if (token) {
                    request.headers = request.headers || {};
                    request.headers["Authorization"] = "Bearer " + token;
                }
            }
            return request;
        },

        onResponse: function (response) {
            try {
                var body = response.body || response.obj;
                var token = body && body.data && body.data.token;
                if (response.ok && token && TOKEN_ENDPOINTS.test(pathOf(response.url)) && window.ui) {
                    // Same as pasting the token into Authorize; it is saved, then the watcher below
                    // loads the new endpoint list.
                    var ui = window.ui;
                    var schema = ui.specSelectors.specJson().getIn(["components", "securitySchemes", SCHEME]);
                    var auth = {};
                    auth[SCHEME] = { name: SCHEME, schema: schema, value: token };
                    ui.authActions.authorizeWithPersistOption(auth);
                }
            } catch (e) {
                // Never break the response display.
            }
            return response;
        }
    };

    // Authorize, Logout and the login above all change the saved token: load the endpoint list again
    // for the new token. Only the list is refreshed, not the page. Once logged in, the list no longer
    // has the login endpoint; Logout brings it back.
    window.setInterval(function () {
        var token = savedToken();
        if (token === loadedToken)
            return;
        loadedToken = token;

        var ui = window.ui;
        var url = ui && ui.specSelectors && ui.specSelectors.url && ui.specSelectors.url();
        if (url && ui.specActions && ui.specActions.download)
            ui.specActions.download(url);   // uses onRequest above, so the new token is sent
        else
            window.location.reload();
    }, 500);
})();
