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
      SendMessage(gameObjectName, "OnBrowserWebSocketOpen", "");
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
