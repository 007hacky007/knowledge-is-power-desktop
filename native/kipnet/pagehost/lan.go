package pagehost

import (
	"fmt"
	"mime"
	"net"
	"net/http"
	"os"
	"path"
	"path/filepath"
	"strconv"
	"strings"
	"time"
)

// DefaultLANPort is the fixed port the phone page is served on in LAN mode.
const DefaultLANPort = 8777

// LANConfig of a LAN page host: plain http on the LAN address, no tunnel, no internet needed.
type LANConfig struct {
	Dir  string // the phone page (index.html at its root)
	IP   string // LAN IPv4 shown in the page address
	Port int    // first port to try (0 = DefaultLANPort); the next 9 are tried when it is busy
}

// StartLAN serves cfg.Dir on <ip>:<port> (the LAN address only) and is Ready at once with the address
// http://<ip>:<port>/ . Game traffic does not use this server: phones talk WebRTC to the UDP port.
func StartLAN(cfg LANConfig) (*Host, error) {
	st, err := os.Stat(cfg.Dir)
	if err != nil || !st.IsDir() {
		return nil, fmt.Errorf("phone page folder not found: %s", cfg.Dir)
	}
	if _, err := os.Stat(cfg.Dir + string(os.PathSeparator) + "index.html"); err != nil {
		return nil, fmt.Errorf("no index.html in the phone page folder: %s", cfg.Dir)
	}
	if p := net.ParseIP(cfg.IP); p == nil || p.To4() == nil {
		return nil, fmt.Errorf("bad LAN IPv4 %q", cfg.IP)
	}
	port := cfg.Port
	if port == 0 {
		port = DefaultLANPort
	}
	var ln net.Listener
	for i := 0; i < 10 && port+i <= 65535; i++ {
		ln, err = net.Listen("tcp4", net.JoinHostPort(cfg.IP, strconv.Itoa(port+i)))
		if err == nil {
			break
		}
	}
	if ln == nil || err != nil {
		return nil, fmt.Errorf("cannot serve the phone page: TCP ports %d..%d in use", port, port+9)
	}
	h := &Host{cfg: Config{Dir: cfg.Dir}, ln: ln, stop: make(chan struct{}), done: make(chan struct{})}
	h.srv = &http.Server{Handler: lanHandler(cfg.Dir), ReadHeaderTimeout: 10 * time.Second}
	close(h.done) // no tunnel loop
	_, p, _ := net.SplitHostPort(ln.Addr().String())
	h.state, h.url = Ready, "http://"+net.JoinHostPort(cfg.IP, p)+"/"
	go h.srv.Serve(ln)
	return h, nil
}

// safeFS exposes only regular files below root: no dot segments, no symlinks leading outside,
// no directory listings (a directory is served only through its index.html).
type safeFS struct{ root string }

func (f safeFS) Open(name string) (http.File, error) {
	clean := path.Clean("/" + name)
	for _, seg := range strings.Split(clean, "/") {
		if strings.HasPrefix(seg, ".") || strings.Contains(seg, "~") { // "~": Windows 8.3 short names
			return nil, os.ErrNotExist
		}
	}
	rootReal, err := filepath.EvalSymlinks(f.root)
	if err != nil {
		return nil, os.ErrNotExist
	}
	full, err := filepath.EvalSymlinks(filepath.Join(rootReal, filepath.FromSlash(clean)))
	if err != nil {
		return nil, os.ErrNotExist
	}
	if full != rootReal && !strings.HasPrefix(full, rootReal+string(os.PathSeparator)) {
		return nil, os.ErrNotExist
	}
	// the canonical path again: a short name or a symlink may have led to a dotfile
	if rel, err := filepath.Rel(rootReal, full); err != nil {
		return nil, os.ErrNotExist
	} else if rel != "." {
		for _, seg := range strings.Split(filepath.ToSlash(rel), "/") {
			if strings.HasPrefix(seg, ".") || strings.Contains(seg, "~") {
				return nil, os.ErrNotExist
			}
		}
	}
	fi, err := os.Stat(full)
	if err != nil {
		return nil, os.ErrNotExist
	}
	if fi.IsDir() {
		if ix, err := os.Stat(filepath.Join(full, "index.html")); err != nil || !ix.Mode().IsRegular() {
			return nil, os.ErrNotExist
		}
	} else if !fi.Mode().IsRegular() {
		return nil, os.ErrNotExist
	}
	file, err := os.Open(full)
	if err != nil {
		return nil, os.ErrNotExist
	}
	return file, nil
}

func lanHandler(dir string) http.Handler {
	mime.AddExtensionType(".webmanifest", "application/manifest+json")
	mime.AddExtensionType(".js", "text/javascript; charset=utf-8")
	mime.AddExtensionType(".mjs", "text/javascript; charset=utf-8")
	files := http.FileServer(safeFS{dir})
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("X-Content-Type-Options", "nosniff")
		if r.Method != http.MethodGet && r.Method != http.MethodHead {
			http.Error(w, "method not allowed", http.StatusMethodNotAllowed)
			return
		}
		if p := path.Clean("/" + r.URL.Path); p == "/" || p == "/index.html" || p == "/sw.js" {
			w.Header().Set("Cache-Control", "no-cache")
		}
		files.ServeHTTP(w, r)
	})
}
