import json
import re
import urllib.error
import urllib.parse
import urllib.request
import http.cookiejar
import sys

BASE = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5080"
results = []


def check(name, condition, detail=""):
    results.append((name, bool(condition), detail))
    print(("PASS" if condition else "FAIL"), "-", name, ("| " + str(detail)) if detail else "")


def api(method, path, token=None, body=None):
    data = json.dumps(body).encode() if body is not None else None
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    request = urllib.request.Request(BASE + path, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(request) as response:
            raw = response.read()
            return response.status, dict(response.headers), json.loads(raw) if raw else None
    except urllib.error.HTTPError as error:
        raw = error.read()
        try:
            parsed = json.loads(raw)
        except Exception:
            parsed = raw.decode("utf-8", "replace")[:300]
        return error.code, dict(error.headers), parsed


def api_login(email, password):
    return api("POST", "/api/auth/login", body={"email": email, "password": password})


def http_code(opener, request):
    try:
        with opener.open(request) as response:
            return response.status
    except urllib.error.HTTPError as error:
        return error.code


print("=== JWT ===")
status, _, body = api_login("patient@medcenter.local", "Patient123!")
check("patient login 200", status == 200, status)
patient_token = body["token"]
check("JWT roles claim", "Patient" in body["roles"], body.get("roles"))

status, _, body2 = api_login("patient2@medcenter.local", "Patient123!")
patient2_token = body2["token"]

status, _, admin_body = api_login("admin@medcenter.local", "Admin123!")
admin_token = admin_body["token"]
check("admin login 200", status == 200)
check("admin role claim", "Admin" in admin_body["roles"], admin_body["roles"])

status, _, _ = api("POST", "/api/auth/login", body={
    "email": "patient@medcenter.local", "password": "wrong-password"})
check("bad password 401", status == 401, status)

status, _, me = api("GET", "/api/auth/me", patient_token)
check("/api/auth/me 200", status == 200)
check("me roles from JWT", me["roles"] == ["Patient"], me)

print("=== API v1 scoping ===")
status, _, mine = api("GET", "/api/v1/appointments", patient_token)
check("patient GET v1 200", status == 200, status)
check("patient sees own records", len(mine) >= 1, len(mine))

status, _, all_items = api("GET", "/api/v1/appointments", admin_token)
check("admin GET all 200", status == 200, status)
check("admin sees all", len(all_items) >= len(mine), (len(all_items), len(mine)))

mine_ids = {item["id"] for item in mine}
foreign_id = next((item["id"] for item in all_items if item["id"] not in mine_ids), None)
if foreign_id:
    status, _, _ = api("GET", f"/api/v1/appointments/{foreign_id}", patient_token)
    check("foreign appointment 403", status == 403, status)

status, _, _ = api("GET", "/api/v1/appointments/999999", patient_token)
check("missing appointment 404", status == 404, status)

print("=== API v1 CRUD ===")
status, headers, created = api("POST", "/api/v1/appointments", patient_token, {
    "timeSlotId": 12, "complaint": "API v1: боль в груди"})
check("create 201", status == 201, status)
check("Location header", "Location" in headers, headers.get("Location"))
appointment_id = created["id"]

status, _, updated = api("PUT", f"/api/v1/appointments/{appointment_id}", patient_token, {
    "complaint": "API v1: обновлённая жалоба"})
check("update 200", status == 200, status)
check("complaint updated", updated.get("complaint") == "API v1: обновлённая жалоба")

status, _, _ = api("PUT", f"/api/v1/appointments/{appointment_id}", patient_token, {
    "status": "Confirmed"})
check("patient cannot confirm 403", status == 403, status)

status, _, problem = api("POST", "/api/v1/appointments", patient_token, {
    "timeSlotId": 12, "complaint": "x" * 1200})
check("invalid payload 400", status == 400, status)
check("ProblemDetails on 400", isinstance(problem, dict) and problem.get("title") is not None)

status, _, _ = api("DELETE", f"/api/v1/appointments/{appointment_id}", patient_token)
check("delete 204", status == 204, status)
status, _, _ = api("DELETE", f"/api/v1/appointments/{appointment_id}", patient_token)
check("delete again 404", status == 404, status)

print("=== API v2 ===")
status, _, v2created = api("POST", "/api/v2/appointments", patient_token, {
    "timeSlotId": 13, "complaint": "API v2: нужна ЭКГ", "serviceIds": [3]})
check("v2 create 201", status == 201, status)
check("v2 has roomNumber", "roomNumber" in v2created)
check("v2 has services", len(v2created.get("services", [])) == 1, v2created.get("services"))
v2_id = v2created["id"]

status, _, v2list = api("GET", "/api/v2/appointments", patient_token)
check("v2 list 200", status == 200, status)
check("v2 has totalPrice", "totalPrice" in v2list[0])

status, _, _ = api("DELETE", f"/api/v2/appointments/{v2_id}", patient_token)
check("v2 delete 204", status == 204, status)

status, _, _ = api("GET", "/api/v1/appointments", None)
check("no token 401", status == 401, status)

print("=== Cookie auth + CSRF ===")
jar = http.cookiejar.CookieJar()
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))

login_html = opener.open(BASE + "/Account/Login").read().decode("utf-8")
match = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', login_html)
check("login page has antiforgery token", match is not None)
token = match.group(1) if match else ""

form = urllib.parse.urlencode({
    "Input.Email": "patient@medcenter.local",
    "Input.Password": "Patient123!"}).encode()

request = urllib.request.Request(BASE + "/Account/Login", data=form,
                                 headers={"Content-Type": "application/x-www-form-urlencoded"})
check("POST without CSRF -> 400", http_code(opener, request) == 400)

form_with_token = urllib.parse.urlencode({
    "Input.Email": "patient@medcenter.local",
    "Input.Password": "Patient123!",
    "__RequestVerificationToken": token}).encode()
request = urllib.request.Request(BASE + "/Account/Login", data=form_with_token,
                                 headers={"Content-Type": "application/x-www-form-urlencoded"})
with opener.open(request) as response:
    page_html = response.read().decode("utf-8")
    check("login with CSRF 200", response.status == 200)
    check("authenticated page shows full name", "Пётр Пациентов" in page_html)

layout_token = re.search(r'name="csrf-token" content="([^"]+)"', page_html)
check("page has csrf meta", layout_token is not None)
csrf_header = layout_token.group(1) if layout_token else ""

print("=== XSS ===")
status, _, xss_created = api("POST", "/api/v1/appointments", patient_token, {
    "timeSlotId": 14, "complaint": "XSS <script>alert('XSS')</script>"})
check("xss appointment created", status == 201, status)
xss_id = xss_created["id"]

page_html = opener.open(BASE + "/MyAppointments").read().decode("utf-8")
check("XSS payload encoded", "&lt;script&gt;" in page_html)
check("XSS payload not raw", "<script>alert('XSS')</script>" not in page_html)

print("=== AJAX ===")
status, _, ajax_created = api("POST", "/api/v1/appointments", patient_token, {
    "timeSlotId": 15, "complaint": "Для AJAX-отмены"})
ajax_id = ajax_created["id"]

xhr_headers = {
    "X-Requested-With": "XMLHttpRequest",
    "Content-Type": "application/x-www-form-urlencoded",
    "X-CSRF-TOKEN": csrf_header}

request = urllib.request.Request(
    BASE + f"/MyAppointments?handler=Cancel&id={ajax_id}",
    data=b"", headers=xhr_headers, method="POST")
with opener.open(request) as response:
    ajax_payload = json.loads(response.read())
    check("AJAX cancel 200", response.status == 200)
    check("AJAX returns cancelled status", ajax_payload.get("status") == "cancelled", ajax_payload)

status, _, ajax_created2 = api("POST", "/api/v1/appointments", patient_token, {
    "timeSlotId": 16, "complaint": "Для проверки CSRF"})
request = urllib.request.Request(
    BASE + f"/MyAppointments?handler=Cancel&id={ajax_created2['id']}",
    data=b"", headers={"X-Requested-With": "XMLHttpRequest"}, method="POST")
check("AJAX without CSRF -> 400", http_code(opener, request) == 400)

request = urllib.request.Request(
    BASE + "/MyAppointments?handler=Cancel&id=1", data=b"",
    headers={"X-Requested-With": "XMLHttpRequest"}, method="POST")
check("AJAX anonymous -> 401", http_code(urllib.request.build_opener(), request) == 401)

print("=== Roles / 403 ===")
check("patient on admin page -> 403", http_code(opener, urllib.request.Request(BASE + "/Admin/Dashboard")) == 403)
check("patient on doctor page -> 403", http_code(opener, urllib.request.Request(BASE + "/Doctor/Dashboard")) == 403)

admin_jar = http.cookiejar.CookieJar()
admin_opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(admin_jar))
admin_html = admin_opener.open(BASE + "/Account/Login").read().decode()
admin_token_form = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', admin_html).group(1)
admin_form = urllib.parse.urlencode({
    "Input.Email": "admin@medcenter.local",
    "Input.Password": "Admin123!",
    "__RequestVerificationToken": admin_token_form}).encode()
with admin_opener.open(urllib.request.Request(
        BASE + "/Account/Login", data=admin_form,
        headers={"Content-Type": "application/x-www-form-urlencoded"})) as response:
    check("admin login page 200", response.status == 200)
    check("admin sees panel", "Панель администратора" in response.read().decode())
check("admin page 200", http_code(admin_opener, urllib.request.Request(BASE + "/Admin/Dashboard")) == 200)

print("=== SignalR ===")
check("hub anonymous -> 401", http_code(
    urllib.request.build_opener(),
    urllib.request.Request(BASE + "/hubs/notifications/negotiate?negotiateVersion=1", data=b"", method="POST")) == 401)
check("hub authenticated -> 200", http_code(
    opener,
    urllib.request.Request(BASE + "/hubs/notifications/negotiate?negotiateVersion=1", data=b"", method="POST")) == 200)

print()
failed = [name for name, ok, _ in results if not ok]
print(f"TOTAL: {len(results)}, PASSED: {len(results) - len(failed)}, FAILED: {len(failed)}")
if failed:
    print("FAILED:", failed)
