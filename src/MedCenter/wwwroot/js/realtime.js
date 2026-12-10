(function () {
    'use strict';

    var config = document.getElementById('realtime-config');
    if (!config || config.dataset.authenticated !== 'true') {
        return;
    }

    if (!window.signalR || !window.medcenter) {
        return;
    }

    var feed = document.getElementById('live-feed');

    function addFeed(text) {
        if (!feed || !text) {
            return;
        }

        var placeholder = feed.querySelector('.muted');
        if (placeholder) {
            placeholder.remove();
        }

        var item = document.createElement('li');
        item.className = 'feed-item';

        var time = document.createElement('span');
        time.className = 'feed-time';
        time.textContent = new Date().toLocaleTimeString('ru-RU', {
            hour: '2-digit',
            minute: '2-digit'
        });

        var body = document.createElement('span');
        body.textContent = text;

        item.appendChild(time);
        item.appendChild(body);
        feed.prepend(item);

        while (feed.children.length > 12) {
            feed.lastElementChild.remove();
        }
    }

    var connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/notifications')
        .withAutomaticReconnect([0, 2000, 5000, 10000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    connection.on('AppointmentCreated', function (payload) {
        addFeed(payload.message);
        window.medcenter.toast(payload.message, 'info');
    });

    connection.on('AppointmentStatusChanged', function (payload) {
        window.medcenter.updateStatus(payload.id, payload.status, payload.statusText);
        addFeed(payload.message + ': ' + payload.statusText);
        window.medcenter.toast(payload.message, 'success');
    });

    connection.on('SlotBlocked', function (payload) {
        addFeed(payload.message);
        window.medcenter.toast(payload.message, 'info');
    });

    connection.on('PresenceChanged', function (payload) {
        document.querySelectorAll('.online-count-value').forEach(function (element) {
            element.textContent = payload.online;
        });
    });

    connection.onreconnected(function () {
        // После переподключения соединение не наследует группы — вступаем заново
        connection.invoke('RejoinGroups').catch(function () { });
        addFeed('Соединение восстановлено, состояние синхронизируется');

        // SignalR не хранит события для офлайн-клиентов: источник истины — БД,
        // поэтому после reconnect перечитываем актуальные статусы со страницы.
        if (document.getElementById('live-feed') || document.querySelector('[data-appointment]')) {
            window.setTimeout(function () {
                window.location.reload();
            }, 800);
        }
    });

    connection.onclose(function () {
        addFeed('Соединение потеряно, идёт переподключение…');
    });

    connection.start()
        .then(function () {
            return connection.invoke('GetOnlineCount');
        })
        .then(function (count) {
            document.querySelectorAll('.online-count-value').forEach(function (element) {
                element.textContent = count;
            });
        })
        .catch(function () {
            addFeed('Не удалось подключиться к серверу уведомлений');
        });
})();
