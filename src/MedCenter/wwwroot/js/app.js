(function () {
    'use strict';

    var csrfMeta = document.querySelector('meta[name="csrf-token"]');
    var csrfToken = csrfMeta ? csrfMeta.getAttribute('content') : '';
    var toastStack = document.getElementById('toasts');

    function toast(message, type) {
        if (!toastStack || !message) {
            return;
        }

        var element = document.createElement('div');
        element.className = 'toast toast-' + (type || 'info');
        element.textContent = message;
        toastStack.appendChild(element);

        window.setTimeout(function () {
            element.classList.add('toast-hide');
        }, 3600);
        window.setTimeout(function () {
            element.remove();
        }, 4200);
    }

    async function postForm(url, data) {
        var body = new URLSearchParams(data || {});
        var response;

        try {
            response = await fetch(url, {
                method: 'POST',
                credentials: 'same-origin',
                headers: {
                    'X-CSRF-TOKEN': csrfToken,
                    'X-Requested-With': 'XMLHttpRequest',
                    'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8'
                },
                body: body.toString()
            });
        } catch (error) {
            toast('Ошибка сети. Проверьте подключение.', 'error');
            return null;
        }

        if (response.status === 401) {
            toast('Сессия истекла. Войдите снова.', 'error');
            window.setTimeout(function () {
                window.location.href = '/Account/Login';
            }, 1500);
            return null;
        }

        if (response.status === 403) {
            toast('Недостаточно прав для этого действия.', 'error');
            return null;
        }

        var payload = null;
        try {
            payload = await response.json();
        } catch (error) {
            payload = null;
        }

        if (!response.ok) {
            var message = payload && payload.message
                ? payload.message
                : 'Ошибка запроса (' + response.status + ')';
            toast(message, 'error');
            return null;
        }

        return payload;
    }

    function updateStatus(id, status, statusText) {
        if (!id || !status) {
            return;
        }

        var cards = document.querySelectorAll('[data-appointment="' + id + '"]');
        cards.forEach(function (card) {
            var badge = card.querySelector('[data-status]');
            if (badge) {
                badge.textContent = statusText;
                badge.className = 'badge status-' + status;
            }

            if (status === 'cancelled' || status === 'completed' || status === 'noshow') {
                card.querySelectorAll('[data-action="cancel-appointment"], [data-action="admin-cancel"], [data-action="confirm-appointment"], [data-action="attendance"]').forEach(function (button) {
                    button.remove();
                });
            } else if (status === 'confirmed') {
                card.querySelectorAll('[data-action="confirm-appointment"]').forEach(function (button) {
                    button.remove();
                });
            }
        });
    }

    function handleResult(result) {
        if (!result || result.ok !== true) {
            return false;
        }

        updateStatus(result.id, result.status, result.statusText);
        toast(result.message || 'Готово', 'success');
        return true;
    }

    function updateTodayCount(delta) {
        var element = document.getElementById('today-count');
        if (!element) {
            return;
        }

        var value = parseInt(element.textContent, 10) || 0;
        element.textContent = Math.max(0, value + delta);
    }

    function updateCancelledCount(delta) {
        var element = document.getElementById('cancelled-count');
        if (!element) {
            return;
        }

        var value = parseInt(element.textContent, 10) || 0;
        element.textContent = Math.max(0, value + delta);
    }

    document.addEventListener('click', async function (event) {
        var button = event.target.closest('[data-action]');
        if (!button || button.disabled) {
            return;
        }

        var action = button.getAttribute('data-action');
        var id = button.getAttribute('data-id');
        var result = null;

        button.disabled = true;

        try {
            if (action === 'cancel-appointment') {
                result = await postForm('/MyAppointments?handler=Cancel&id=' + encodeURIComponent(id));
                handleResult(result);
                return;
            }

            if (action === 'admin-cancel') {
                result = await postForm('/Admin/Dashboard?handler=Cancel&id=' + encodeURIComponent(id));
                if (handleResult(result)) {
                    updateTodayCount(-1);
                    updateCancelledCount(1);
                }
                return;
            }

            if (action === 'confirm-appointment') {
                result = await postForm('/Doctor/Dashboard?handler=Confirm&id=' + encodeURIComponent(id));
                handleResult(result);
                return;
            }

            if (action === 'attendance') {
                var attendance = button.getAttribute('data-attendance') || 'attended';
                result = await postForm(
                    '/Doctor/Dashboard?handler=Attendance&id=' + encodeURIComponent(id) +
                    '&attendance=' + encodeURIComponent(attendance));
                handleResult(result);
                return;
            }

            if (action === 'block-slot') {
                var slotId = button.getAttribute('data-slot-id');
                result = await postForm('/Doctor/Dashboard?handler=BlockSlot&slotId=' + encodeURIComponent(slotId));

                if (result && result.ok) {
                    var row = button.closest('[data-slot]');
                    if (row) {
                        var badge = row.querySelector('[data-slot-status]');
                        if (badge) {
                            badge.textContent = result.isBlocked ? 'Заблокирован' : 'Свободен';
                            badge.className = 'badge ' + (result.isBlocked ? 'status-cancelled' : 'badge-soft');
                        }
                    }
                    button.textContent = result.isBlocked ? 'Разблокировать' : 'Заблокировать';
                    toast(result.message, 'success');
                }
                return;
            }

            if (action === 'toggle-lock') {
                result = await postForm('/Admin/Users?handler=ToggleLock&id=' + encodeURIComponent(id));

                if (result && result.ok) {
                    var userRow = button.closest('[data-user]');
                    if (userRow) {
                        var statusBadge = userRow.querySelector('[data-user-status]');
                        if (statusBadge) {
                            statusBadge.textContent = result.isLocked ? 'Заблокирован' : 'Активен';
                            statusBadge.className = 'badge ' + (result.isLocked ? 'status-cancelled' : 'status-confirmed');
                        }
                    }
                    button.textContent = result.isLocked ? 'Разблокировать' : 'Заблокировать';
                    toast(result.message, 'success');
                }
            }
        } finally {
            button.disabled = false;
        }
    });

    window.medcenter = Object.assign(window.medcenter || {}, {
        toast: toast,
        postForm: postForm,
        updateStatus: updateStatus
    });
})();
