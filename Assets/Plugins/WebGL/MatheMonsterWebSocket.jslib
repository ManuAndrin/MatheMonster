mergeInto(LibraryManager.library, {
  MMWebSocketConnect: function (gameObjectNamePtr, urlPtr) {
    var gameObjectName = UTF8ToString(gameObjectNamePtr);
    var url = UTF8ToString(urlPtr);

    if (!window.MMWebSocketProbeSockets) {
      window.MMWebSocketProbeSockets = {};
    }

    var existing = window.MMWebSocketProbeSockets[gameObjectName];
    if (existing) {
      try { existing.close(); } catch (e) {}
    }

    var socket;
    try {
      socket = new WebSocket(url);
    } catch (error) {
      SendMessage(gameObjectName, "OnBrowserWebSocketError", String(error));
      return;
    }

    window.MMWebSocketProbeSockets[gameObjectName] = socket;

    socket.onopen = function () {
      var savedToken = "";
      try { savedToken = window.sessionStorage.getItem("MatheMonster.ResumeToken") || ""; } catch (e) {}
      SendMessage(gameObjectName, "OnBrowserWebSocketOpen", savedToken);
    };

    socket.onmessage = function (event) {
      SendMessage(gameObjectName, "OnBrowserWebSocketMessage", String(event.data));
    };

    socket.onerror = function () {
      SendMessage(
        gameObjectName,
        "OnBrowserWebSocketError",
        "Connection failed. Check the server URL, server process, and browser console."
      );
    };

    socket.onclose = function (event) {
      SendMessage(
        gameObjectName,
        "OnBrowserWebSocketClose",
        String(event.code) + (event.reason ? ": " + event.reason : "")
      );

      if (window.MMWebSocketProbeSockets &&
          window.MMWebSocketProbeSockets[gameObjectName] === socket) {
        delete window.MMWebSocketProbeSockets[gameObjectName];
      }
    };
  },

  MMWebSocketSend: function (gameObjectNamePtr, messagePtr) {
    var gameObjectName = UTF8ToString(gameObjectNamePtr);
    var message = UTF8ToString(messagePtr);
    var sockets = window.MMWebSocketProbeSockets;
    var socket = sockets ? sockets[gameObjectName] : null;

    if (socket && socket.readyState === WebSocket.OPEN) {
      socket.send(message);
    }
  },


  MMWebClipboardCopy: function (gameObjectNamePtr, textPtr) {
    var gameObjectName = UTF8ToString(gameObjectNamePtr);
    var text = UTF8ToString(textPtr);

    function reportSuccess() {
      SendMessage(gameObjectName, "OnBrowserClipboardCopied", "");
    }

    function reportFailure(error) {
      SendMessage(
        gameObjectName,
        "OnBrowserClipboardError",
        error ? String(error) : "Clipboard access was denied."
      );
    }

    function fallbackCopy() {
      var textArea = document.createElement("textarea");
      textArea.value = text;
      textArea.setAttribute("readonly", "");
      textArea.style.position = "fixed";
      textArea.style.left = "-9999px";
      document.body.appendChild(textArea);
      textArea.select();

      var copied = false;
      try {
        copied = document.execCommand("copy");
      } catch (error) {
        document.body.removeChild(textArea);
        reportFailure(error);
        return;
      }

      document.body.removeChild(textArea);
      if (copied) reportSuccess();
      else reportFailure("The browser did not allow clipboard access.");
    }

    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(reportSuccess).catch(fallbackCopy);
    } else {
      fallbackCopy();
    }
  },


  MMWebSocketHasResumeToken: function () {
    try {
      var token = window.sessionStorage.getItem("MatheMonster.ResumeToken") || "";
      if (!token) return 0;
      var disconnectedAt = parseInt(
        window.sessionStorage.getItem("MatheMonster.ResumeDisconnectedAt") || "0", 10);
      if (disconnectedAt > 0 && Date.now() - disconnectedAt >= 90000) {
        window.sessionStorage.removeItem("MatheMonster.ResumeToken");
        window.sessionStorage.removeItem("MatheMonster.ResumeDisconnectedAt");
        return 0;
      }
      return 1;
    } catch (e) { return 0; }
  },

  MMWebSocketMarkResumeDisconnected: function () {
    try {
      if (window.sessionStorage.getItem("MatheMonster.ResumeToken")) {
        window.sessionStorage.setItem("MatheMonster.ResumeDisconnectedAt", String(Date.now()));
      }
    } catch (e) {}
  },

  MMWebSocketSaveResumeToken: function (gameObjectNamePtr, tokenPtr) {
    var token = UTF8ToString(tokenPtr);
    try {
      if (token) {
        window.sessionStorage.setItem("MatheMonster.ResumeToken", token);
        window.sessionStorage.removeItem("MatheMonster.ResumeDisconnectedAt");
      } else {
        window.sessionStorage.removeItem("MatheMonster.ResumeToken");
        window.sessionStorage.removeItem("MatheMonster.ResumeDisconnectedAt");
      }
    } catch (e) {}
  },
  MMWebSocketClose: function (gameObjectNamePtr) {
    var gameObjectName = UTF8ToString(gameObjectNamePtr);
    var sockets = window.MMWebSocketProbeSockets;
    var socket = sockets ? sockets[gameObjectName] : null;

    if (socket) {
      try { socket.close(); } catch (e) {}
      delete sockets[gameObjectName];
    }
  }
});
