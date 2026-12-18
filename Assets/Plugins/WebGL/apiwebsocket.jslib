/*
 * WebSocket bridge for Unity WebGL (hypothetical API WebSocket).
 * Events are JSON messages sent to OnApiWebSocketJsEvent on the bridge object.
 */
mergeInto(LibraryManager.library, {
  ApiWebSocket_Connect: function (id, targetPtr, urlPtr) {
    var target = UTF8ToString(targetPtr);
    var url = UTF8ToString(urlPtr);

    if (typeof WebSocket === 'undefined') {
      setTimeout(function () {
        SendMessage(target, 'OnApiWebSocketJsEvent', JSON.stringify({ type: 'error', message: 'WebSocket is not available' }));
      }, 0);
      return;
    }

    if (!Module.apiWebSockets) Module.apiWebSockets = {};

    var socket = new WebSocket(url);
    Module.apiWebSockets[id] = socket;

    socket.onopen = function () {
      SendMessage(target, 'OnApiWebSocketJsEvent', JSON.stringify({ type: 'open' }));
    };

    socket.onmessage = function (event) {
      var data = typeof event.data === 'string' ? event.data : String(event.data);
      SendMessage(target, 'OnApiWebSocketJsEvent', JSON.stringify({ type: 'message', data: data }));
    };

    socket.onclose = function () {
      SendMessage(target, 'OnApiWebSocketJsEvent', JSON.stringify({ type: 'close' }));
    };

    socket.onerror = function () {
      SendMessage(target, 'OnApiWebSocketJsEvent', JSON.stringify({ type: 'error', message: 'WebSocket error' }));
    };
  },

  ApiWebSocket_Send: function (id, textPtr) {
    var socket = Module.apiWebSockets && Module.apiWebSockets[id];
    if (socket && socket.readyState === 1)
      socket.send(UTF8ToString(textPtr));
  },

  ApiWebSocket_Close: function (id) {
    var socket = Module.apiWebSockets && Module.apiWebSockets[id];
    if (!socket)
      return;

    delete Module.apiWebSockets[id];
    socket.onopen = socket.onmessage = socket.onclose = socket.onerror = null;
    try { socket.close(); } catch (e) {}
  }
});
