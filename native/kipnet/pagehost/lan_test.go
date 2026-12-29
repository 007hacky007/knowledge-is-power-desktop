package pagehost_test

import (
	"bufio"
	"context"
	"fmt"
	"io"
	"net"
	"net/http"
	"os"
	"path/filepath"
	"regexp"
	"strings"
	"testing"
	"time"

	"kipnet/client"
	"kipnet/pagehost"
	"kipnet/server"
)

var (
	importRe = regexp.MustCompile(`(?:from\s+|import\s*\(\s*|import\s+)['"](\.{1,2}/[^'"]+)['"]`)
	assetRe  = regexp.MustCompile(`(?:src|href)="([^"#:]+)"`)
)

// TestPhoneJoinsOverLAN plays the real flow without Unity: the game side starts the UDP server
// and the LAN page host, a "phone" loads the page and every module it imports over the LAN IP
// (never localhost), then joins from the QR address with the same handshake the page does.
func TestPhoneJoinsOverLAN(t *testing.T) {
	lan, err := server.SelectLANIP(server.RouteIP(), server.SystemInterfaces())
	if err != nil {
		t.Skip("no LAN address on this machine: ", err)
	}
	ip := lan.String()
	web, _ := filepath.Abs(filepath.Join("..", "..", "..", "web"))
	if d := os.Getenv("KIP_PAGE_DIR"); d != "" { // e.g. work/web-dist, the built art page
		web = d
	}
	if _, err := os.Stat(filepath.Join(web, "index.html")); err != nil {
		t.Skip("web/ not found")
	}

	srv, err := server.Start(server.Config{UDPPort: 0, LANIP: ip, CertPath: filepath.Join(t.TempDir(), "dtls.pem"), LogLevel: server.LogOff})
	if err != nil {
		t.Fatal(err)
	}
	defer srv.Stop()
	h, err := pagehost.StartLAN(pagehost.LANConfig{Dir: web, IP: ip, Port: 0})
	if err != nil {
		t.Fatal(err)
	}
	defer h.Stop()
	st, pageURL, _ := h.State()
	if st != pagehost.Ready || !strings.HasPrefix(pageURL, "http://"+ip+":") {
		t.Fatalf("state %v url %q", st, pageURL)
	}

	// The phone's HTTP client: refuses to talk to anything but the LAN IP.
	hc := &http.Client{Timeout: 10 * time.Second, Transport: &http.Transport{
		DialContext: func(ctx context.Context, network, addr string) (net.Conn, error) {
			if host, _, _ := net.SplitHostPort(addr); host != ip {
				return nil, fmt.Errorf("phone tried to reach %s, not the LAN IP %s", addr, ip)
			}
			return (&net.Dialer{}).DialContext(ctx, network, addr)
		}}}
	get := func(url string) string {
		t.Helper()
		r, err := hc.Get(url)
		if err != nil {
			t.Fatal(err)
		}
		defer r.Body.Close()
		b, _ := io.ReadAll(r.Body)
		if r.StatusCode != 200 {
			t.Fatalf("%s: %s", url, r.Status)
		}
		if strings.HasSuffix(url, ".js") && !strings.Contains(r.Header.Get("Content-Type"), "javascript") {
			t.Fatalf("%s served as %q: browsers refuse module scripts", url, r.Header.Get("Content-Type"))
		}
		return string(b)
	}
	index := get(pageURL)
	if !strings.Contains(index, "<title>") {
		t.Fatal("index.html is not the phone page")
	}
	seen := map[string]bool{}
	var crawl func(base, body string)
	crawl = func(base, body string) {
		for _, m := range importRe.FindAllStringSubmatch(body, -1) {
			u := resolve(base, m[1])
			if seen[u] {
				continue
			}
			seen[u] = true
			crawl(u, get(u))
		}
	}
	for _, m := range assetRe.FindAllStringSubmatch(index, -1) {
		u := resolve(pageURL, m[1])
		seen[u] = true
		if body := get(u); strings.HasSuffix(u, ".js") {
			crawl(u, body)
		}
	}
	if len(seen) < 20 {
		t.Fatalf("only %d page files found", len(seen))
	}

	// Join: the QR address is the LAN page URL plus the WebRTC parameters.
	join, err := srv.JoinURL(pageURL)
	if err != nil {
		t.Fatal(err)
	}
	if !strings.HasPrefix(join, "http://"+ip+":") || !strings.Contains(join, "#h="+ip+"&p=") || strings.Contains(join, "localhost") {
		t.Fatalf("join URL %q", join)
	}
	_, params, err := client.ParseJoinURL(join)
	if err != nil {
		t.Fatal(err)
	}
	ctx, cancel := context.WithTimeout(context.Background(), 15*time.Second)
	defer cancel()
	c, err := client.Dial(ctx, params, client.Options{PingInterval: -1})
	if err != nil {
		t.Fatalf("WebRTC over %s without STUN: %v", ip, err)
	}
	defer c.Close()
	if err := c.Hello("lan-phone-1"); err != nil {
		t.Fatal(err)
	}
	for {
		ev, err := srv.Next(ctx)
		if err != nil {
			t.Fatal("no hello arrived: ", err)
		}
		if ev.Kind == server.EventText && strings.Contains(string(ev.Data), `"uid":"lan-phone-1"`) {
			break
		}
	}
}

func resolve(base, ref string) string {
	u, err := http.NewRequest("GET", base, nil)
	if err != nil {
		return ref
	}
	r, err := u.URL.Parse(ref)
	if err != nil {
		return ref
	}
	return r.String()
}

func TestStartLANValidation(t *testing.T) {
	if _, err := pagehost.StartLAN(pagehost.LANConfig{Dir: t.TempDir(), IP: "127.0.0.1"}); err == nil {
		t.Fatal("folder without index.html accepted")
	}
	dir := t.TempDir()
	os.WriteFile(filepath.Join(dir, "index.html"), []byte("hi"), 0o644)
	if _, err := pagehost.StartLAN(pagehost.LANConfig{Dir: dir, IP: "nope"}); err == nil {
		t.Fatal("bad IP accepted")
	}
	a, err := pagehost.StartLAN(pagehost.LANConfig{Dir: dir, IP: "127.0.0.1", Port: 18777})
	if err != nil {
		t.Fatal(err)
	}
	defer a.Stop()
	b, err := pagehost.StartLAN(pagehost.LANConfig{Dir: dir, IP: "127.0.0.1", Port: 18777})
	if err != nil {
		t.Fatal(err) // busy port: the next free one is used
	}
	defer b.Stop()
	_, ua, _ := a.State()
	_, ub, _ := b.State()
	if ua != "http://127.0.0.1:18777/" || ub == ua || !strings.HasPrefix(ub, "http://127.0.0.1:1877") {
		t.Fatalf("%q %q", ua, ub)
	}
	a.Stop()
	a.Stop()
}

func TestLANRefusals(t *testing.T) {
	root := t.TempDir()
	outside := t.TempDir()
	os.WriteFile(filepath.Join(outside, "secret.txt"), []byte("secret"), 0o644)
	os.WriteFile(filepath.Join(root, "index.html"), []byte("page"), 0o644)
	os.WriteFile(filepath.Join(root, ".env"), []byte("dot"), 0o644)
	os.MkdirAll(filepath.Join(root, ".git"), 0o755)
	os.WriteFile(filepath.Join(root, ".git", "config"), []byte("dot"), 0o644)
	os.MkdirAll(filepath.Join(root, "js"), 0o755)
	os.WriteFile(filepath.Join(root, "js", "a.js"), []byte("export {}"), 0o644)
	os.Symlink(outside, filepath.Join(root, "link"))
	os.Symlink(filepath.Join(root, ".env"), filepath.Join(root, "pub.txt")) // visible name, dotfile target
	os.WriteFile(filepath.Join(root, "GITIGN~1"), []byte("dot"), 0o644)
	os.Symlink(filepath.Join(outside, "secret.txt"), filepath.Join(root, "s.txt"))
	os.WriteFile(filepath.Join(root, "ok.txt"), []byte("ok"), 0o644)

	h, err := pagehost.StartLAN(pagehost.LANConfig{Dir: root, IP: "127.0.0.1", Port: 18800})
	if err != nil {
		t.Fatal(err)
	}
	defer h.Stop()
	_, base, _ := h.State()
	req := func(method, p string) (int, string, http.Header) {
		c, err := net.Dial("tcp", strings.TrimSuffix(strings.TrimPrefix(base, "http://"), "/"))
		if err != nil {
			t.Fatal(err)
		}
		defer c.Close()
		// raw request so that ../ is not cleaned by a client
		fmt.Fprintf(c, "%s %s HTTP/1.0\r\nHost: x\r\n\r\n", method, p)
		r, err := http.ReadResponse(bufio.NewReader(c), nil)
		if err != nil {
			t.Fatal(err)
		}
		b, _ := io.ReadAll(r.Body)
		return r.StatusCode, string(b), r.Header
	}
	for _, p := range []string{"/js/", "/js", "/link/", "/link/secret.txt", "/s.txt", "/pub.txt", "/GITIGN~1", "/.env", "/.git/config", "/%2eenv",
		"/../secret.txt", "/js/../../secret.txt", "/%2e%2e/secret.txt", "/..%2fsecret.txt"} {
		code, body, _ := req("GET", p)
		if code == 200 || strings.Contains(body, "secret") || strings.Contains(body, "dot") || strings.Contains(body, "a.js") {
			t.Errorf("%s -> %d %q", p, code, body)
		}
	}
	if code, body, hd := req("GET", "/ok.txt"); code != 200 || body != "ok" || hd.Get("X-Content-Type-Options") != "nosniff" {
		t.Errorf("ok.txt %d %q %v", code, body, hd)
	}
	if code, body, _ := req("GET", "/"); code != 200 || body != "page" {
		t.Errorf("index %d %q", code, body)
	}
	if code, _, _ := req("POST", "/"); code != 405 {
		t.Errorf("POST %d", code)
	}
	if code, _, _ := req("HEAD", "/ok.txt"); code != 200 {
		t.Errorf("HEAD %d", code)
	}
}
