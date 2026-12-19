"""L2-052 AC2: open the factory page with 1,000 jobs and measure Largest Contentful Paint
and long tasks while scrolling the job list.

Usage: python scripts/perf-board.py http://localhost:5391 [chrome-executable]
The node must already hold the jobs (see --seed). Prints LCP and the longest task.
"""
import json, sys, time, urllib.request
from playwright.sync_api import sync_playwright

def seed(base, count):
    # The session cookies are Secure (__Host-), which urllib will not send over http://localhost.
    shell = urllib.request.urlopen(base + "/")
    cookies = dict(h.split(";")[0].split("=", 1) for h in shell.headers.get_all("Set-Cookie"))
    token = cookies["__Host-Tutti-CSRF"]
    header = "; ".join(f"{k}={v}" for k, v in cookies.items())
    opener = urllib.request.build_opener()
    kinds = ["spec", "design", "implement", "test", "review", "custom"]
    for i in range(count):
        body = json.dumps({"kind": kinds[i % 6], "title": f"Perf job {i}", "prompt": f"perf {i} {time.time()}"}).encode()
        req = urllib.request.Request(base + "/api/jobs", body, {"Content-Type": "application/json", "X-CSRF-Token": token, "Cookie": header})
        opener.open(req).read()

def measure(base, chrome):
    with sync_playwright() as p:
        browser = p.chromium.launch(executable_path=chrome, args=["--disable-gpu"])
        page = browser.new_page(viewport={"width": 1280, "height": 800})
        page.add_init_script("""
          window.__lcp = 0; window.__long = [];
          new PerformanceObserver(l => { for (const e of l.getEntries()) window.__lcp = e.startTime; }).observe({type: 'largest-contentful-paint', buffered: true});
          new PerformanceObserver(l => { for (const e of l.getEntries()) window.__long.push(e.duration); }).observe({type: 'longtask', buffered: true});
        """)
        page.goto(base + "/", wait_until="domcontentloaded")
        page.wait_for_selector(".job-row", timeout=15000)
        page.wait_for_timeout(1000)
        lcp = page.evaluate("window.__lcp")
        page.evaluate("window.__long = []")
        for _ in range(40):
            page.mouse.move(900, 400)
            page.mouse.wheel(0, 600)
            page.wait_for_timeout(50)
        page.wait_for_timeout(500)
        longest = page.evaluate("Math.max(0, ...window.__long)")
        rows = page.evaluate("document.querySelectorAll('.job-row').length")
        count = page.evaluate("document.querySelector('.job-search__count')?.textContent.trim()")
        rows = f"{rows} (list says {count})"
        browser.close()
        return lcp, longest, rows

if __name__ == "__main__":
    base = sys.argv[1]
    if "--seed" in sys.argv:
        seed(base, 1000)
    chrome = next((a for a in sys.argv[2:] if not a.startswith("--")), None)
    lcp, longest, rows = measure(base, chrome)
    print(f"LCP {lcp:.0f} ms; longest task while scrolling {longest:.0f} ms; rows in DOM {rows}")
    sys.exit(0 if lcp < 2000 and longest <= 50 else 1)
