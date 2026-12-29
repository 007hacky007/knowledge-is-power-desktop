package main

import (
	mrand "math/rand"
	"sync"
	"time"
)

// rand shadows math/rand: one locked source per process, seeded with -seed for reproducible runs
// (the global math/rand source ignores Seed in new Go versions).
var rand = &lockedRand{r: mrand.New(mrand.NewSource(time.Now().UnixNano()))}

type lockedRand struct {
	mu sync.Mutex
	r  *mrand.Rand
}

func (l *lockedRand) seed(s int64) {
	l.mu.Lock()
	l.r = mrand.New(mrand.NewSource(s))
	l.mu.Unlock()
}

func (l *lockedRand) Intn(n int) int {
	l.mu.Lock()
	defer l.mu.Unlock()
	return l.r.Intn(n)
}

func (l *lockedRand) Int31n(n int32) int32 {
	l.mu.Lock()
	defer l.mu.Unlock()
	return l.r.Int31n(n)
}

func (l *lockedRand) Shuffle(n int, swap func(i, j int)) {
	l.mu.Lock()
	defer l.mu.Unlock()
	l.r.Shuffle(n, swap)
}
