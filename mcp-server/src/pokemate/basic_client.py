"""사내 계정 Basic 인증을 쓰는 시스템(Jira, Wiki)의 공통 HTTP 처리."""

import time

import httpx

from .credentials import Credential
from .errors import AuthExpired, NetworkUnreachable, RequestRejected

TIMEOUT_SECONDS = 30.0
RETRY_DELAYS = (2.0, 5.0)


class BasicClient:
    system = ""

    def __init__(self, base_url: str, cred: Credential, transport: httpx.BaseTransport | None = None):
        self.base_url = base_url.rstrip("/")
        self._client = httpx.Client(
            base_url=self.base_url,
            auth=(cred.username, cred.secret),
            timeout=TIMEOUT_SECONDS,
            transport=transport,
            headers={"Accept": "application/json"},
        )

    def _send(self, method: str, path: str, **kwargs) -> httpx.Response:
        for delay in (*RETRY_DELAYS, None):
            try:
                return self._client.request(method, path, **kwargs)
            except (httpx.ConnectError, httpx.ConnectTimeout, httpx.PoolTimeout):
                if delay is None:
                    raise
            except httpx.TimeoutException:
                if method != "GET" or delay is None:
                    raise
            time.sleep(delay)

    def _get(self, path: str, params: dict | None = None) -> httpx.Response:
        try:
            response = self._send("GET", path, params=params)
        except httpx.TransportError as e:
            raise NetworkUnreachable(self.system, str(e)) from e
        if response.status_code in (401, 403):
            raise AuthExpired(self.system, f"HTTP {response.status_code}")
        response.raise_for_status()
        return response

    def _post(self, path: str, body: dict) -> httpx.Response:
        try:
            response = self._send("POST", path, json=body)
        except httpx.TransportError as e:
            raise NetworkUnreachable(self.system, str(e)) from e
        if response.status_code in (401, 403):
            raise AuthExpired(self.system, f"HTTP {response.status_code}")
        if 400 <= response.status_code < 500:
            raise RequestRejected(self.system, _reason(response))
        response.raise_for_status()
        return response

    def _put(self, path: str, body: dict) -> httpx.Response:
        try:
            response = self._send("PUT", path, json=body)
        except httpx.TransportError as e:
            raise NetworkUnreachable(self.system, str(e)) from e
        if response.status_code in (401, 403):
            raise AuthExpired(self.system, f"HTTP {response.status_code}")
        if 400 <= response.status_code < 500:
            raise RequestRejected(self.system, _reason(response))
        response.raise_for_status()
        return response

    def _post_empty(self, path: str, body: dict) -> None:
        try:
            response = self._send("POST", path, json=body)
        except httpx.TransportError as e:
            raise NetworkUnreachable(self.system, str(e)) from e
        if response.status_code in (401, 403):
            raise AuthExpired(self.system, f"HTTP {response.status_code}")
        if 400 <= response.status_code < 500:
            raise RequestRejected(self.system, _reason(response))
        response.raise_for_status()

    def _patch(self, path: str, body) -> None:
        """JSON Patch 전송. 401 은 인증 만료, 403 과 그 밖의 4xx 는 시스템이 거절한 것."""
        try:
            response = self._send("PATCH", path, json=body)
        except httpx.TransportError as e:
            raise NetworkUnreachable(self.system, str(e)) from e
        if response.status_code == 401:
            raise AuthExpired(self.system, "HTTP 401")
        if 400 <= response.status_code < 500:
            raise RequestRejected(self.system, _reason(response))
        response.raise_for_status()


def _reason(response: httpx.Response) -> str:
    """Jira 식 오류 응답({errorMessages, errors})을 한 줄로."""
    try:
        data = response.json()
    except ValueError:
        return f"HTTP {response.status_code}"
    if not isinstance(data, dict):
        return f"HTTP {response.status_code}"
    if data.get("message"):
        return f"HTTP {response.status_code}: {data['message']}"
    parts = list(data.get("errorMessages") or []) + [f"{k}: {v}" for k, v in (data.get("errors") or {}).items()]
    return "; ".join(parts) or f"HTTP {response.status_code}"
