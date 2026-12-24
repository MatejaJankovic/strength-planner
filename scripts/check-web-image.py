"""Gradi web sliku, pokreće je i pita nginx ono što razvojni server ne može da pokaže.

Pokretanje (iz korena repozitorijuma, traži pokrenut Docker):

    python scripts/check-web-image.py

Zašto postoji. nginx.conf i bezbednosna zaglavlja rade samo u isporučenoj slici: pogrešan tip fajla,
zaglavlje koje ispadne iz nekog `location` bloka ili greška koja ne da nginx-u da krene vide se tek na
serveru. Pravi i uklanja samo kontejner i sliku sa imenom ispod.
"""
from __future__ import annotations

import subprocess
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
NAME = "strength-planner-web-check"
PORT = 18089


def docker(*arguments: str, check: bool = True) -> subprocess.CompletedProcess:
    result = subprocess.run(["docker", *arguments], cwd=ROOT, text=True, encoding="utf-8", errors="replace",
                            capture_output=True)
    if check and result.returncode != 0:
        sys.exit(f"docker {' '.join(arguments)} nije uspeo:\n{result.stdout}\n{result.stderr}")
    return result


def fetch(path: str) -> tuple[int, dict[str, str], bytes]:
    try:
        with urllib.request.urlopen(f"http://127.0.0.1:{PORT}{path}", timeout=10) as answer:
            return answer.status, {k.lower(): v for k, v in answer.headers.items()}, answer.read()
    except urllib.error.HTTPError as error:
        return error.code, {k.lower(): v for k, v in error.headers.items()}, error.read()


def check() -> list[str]:
    problems: list[str] = []

    def expect(path: str, content_type: str, cache: str | None = None) -> bytes:
        status, headers, body = fetch(path)
        if status != 200:
            problems.append(f"{path}: odgovor {status}")
        if not headers.get("content-type", "").startswith(content_type):
            problems.append(f"{path}: tip je {headers.get('content-type')}, a treba {content_type}")
        if "default-src 'self'" not in headers.get("content-security-policy", ""):
            problems.append(f"{path}: nema bezbednosnih zaglavlja")
        if cache is not None and cache not in headers.get("cache-control", ""):
            problems.append(f"{path}: Cache-Control je {headers.get('cache-control')}, a treba {cache}")
        return body

    page = expect("/", "text/html").decode("utf-8")
    expect("/index.html", "text/html", cache="no-cache")
    expect("/privacy", "text/html")
    expect("/manifest.webmanifest", "application/manifest+json", cache="no-cache")
    expect("/theme-init.js", "application/javascript", cache="no-cache")
    expect("/icons/logo-132.png", "image/png", cache="no-cache")
    expect("/icons/icon-192.png", "image/png", cache="no-cache")
    expect("/favicon.ico", "image/x-icon", cache="no-cache")
    expect("/logo.png", "image/png", cache="no-cache")
    expect("/3rdpartylicenses.txt", "text/plain")

    styles = page.split('rel="stylesheet" href="')
    if len(styles) < 2:
        problems.append("/: nema stila u stranici")
    else:
        sheet = expect("/" + styles[1].split('"')[0], "text/css", cache="immutable").decode("utf-8")
        font = sheet.split(".woff2")[0].rsplit("url(", 1)[-1].strip("\"'./")
        expect(f"/{font}.woff2", "font/woff2", cache="immutable")

    for missing in ("/nepostojeci-fajl.png", "/icons/nepostojeca.png"):
        status, _, _ = fetch(missing)
        if status != 404:
            problems.append(f"{missing}: odgovor {status}, a treba 404")

    return problems


def main() -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    if docker("ps", "-a", "--filter", f"name=^{NAME}$", "--format", "{{.Names}}").stdout.strip():
        sys.exit(f"Kontejner {NAME} već postoji; ukloni ga pa pokreni ponovo.")

    docker("build", "--tag", NAME, "strength-planner-web")
    try:
        docker("run", "--detach", "--name", NAME, "--publish", f"127.0.0.1:{PORT}:8080", NAME)
        for _ in range(30):
            try:
                if fetch("/")[0] == 200:
                    break
            except OSError:
                time.sleep(1)
        else:
            sys.exit("nginx se nije podigao:\n" + docker("logs", NAME, check=False).stderr)

        problems = check()
    finally:
        docker("rm", "--force", NAME, check=False)
        docker("image", "rm", NAME, check=False)

    print(f"Web slika: {'u redu' if not problems else str(len(problems)) + ' problema'}")
    for problem in problems:
        print("  " + problem)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
