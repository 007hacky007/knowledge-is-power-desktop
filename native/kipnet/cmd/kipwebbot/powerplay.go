package main

import (
	"os"
	"sort"
	"strconv"
	"strings"
	"time"
)

// Power play types (KnowledgeIsPower.PowerPlay.PowerType).
const (
	ppBet           = 1
	ppFreeze        = 4
	ppBomb          = 5
	ppOverload      = 6 // the "Conceal" power: letters of the answers are nibbled away
	ppPaint         = 7
	ppFlashpoints   = 8
	ppMask          = 9
	ppGloopFreeze   = 10
	ppFreezeBomb    = 11
	ppGloopNibblers = 12
)

// Phone-side obstacle sizes of the web page (web/js/ui/components/kip-logic.js); the host only sends type and count.
const (
	iceLayers     = 3
	gloopLayers   = 2
	bombsPerPower = 3
)

// Order in which rare power plays are preferred when several have been used equally often.
var ppPriority = []int{ppBet, ppFlashpoints, ppGloopFreeze, ppFreezeBomb, ppGloopNibblers, ppOverload, ppPaint, ppBomb, ppFreeze}

type ppSlot struct {
	index, typ, target, count int
	targets                   []int
}

type ppPhase struct {
	slots []ppSlot
	self  int
	round int
	n     int // players
}

func asInts(v any) []int {
	var out []int
	arr, _ := v.([]any)
	for _, x := range arr {
		if f, ok := x.(float64); ok {
			out = append(out, int(f))
		}
	}
	return out
}

// ppBegin remembers the offered power plays (the host sends them before it asks for the choice).
func (b *bot) ppBegin(m map[string]any) {
	b.pp = ppPhase{self: -1}
	if rt, ok := m["RoundType"].(float64); ok {
		b.pp.round = int(rt)
	}
	pls, _ := m["PowerPlayPlayers"].([]any)
	b.pp.n = len(pls)
	for _, x := range pls {
		p, _ := x.(map[string]any)
		if self, _ := p["Self"].(bool); self {
			if f, ok := p["SlotIndex"].(float64); ok {
				b.pp.self = int(f)
			}
		}
	}
	ps, _ := m["PowerPlays"].([]any)
	for _, x := range ps {
		p, _ := x.(map[string]any)
		get := func(k string) int { f, _ := p[k].(float64); return int(f) }
		t := get("PowerType")
		if _, ok := p["PowerType"].(float64); !ok || t < 0 {
			continue
		}
		b.pp.slots = append(b.pp.slots, ppSlot{index: get("DisplayIndex"), typ: t, target: get("PowerTarget"),
			count: get("TargetCount"), targets: asInts(p["PowerPlayTargets"])})
	}
}

// usage of each power play type: this bot's own picks plus, with -ppstate, the lines every bot appended to the file.
func (b *bot) ppUsage() map[int]int {
	use := map[int]int{}
	for t, n := range b.ppUsed {
		use[t] += n
	}
	if b.ppState != "" {
		if raw, err := os.ReadFile(b.ppState); err == nil {
			use = map[int]int{}
			for _, l := range strings.Fields(string(raw)) {
				if t, err := strconv.Atoi(l); err == nil {
					use[t]++
				}
			}
		}
	}
	return use
}

func prio(t int) int {
	for i, p := range ppPriority {
		if p == t {
			return i
		}
	}
	return len(ppPriority)
}

// targetIsChosen: the player picks the targets of kOthers(2), kAny(3), kAnyOthers(6) and kMultipleOthers(7).
func targetIsChosen(t int) bool { return t == 2 || t == 3 || t == 6 || t == 7 }

// ppRequest answers the host's request. The choice is made after a random stagger so that bots sharing -ppstate see each
// other's picks and spread over the types.
func (b *bot) ppRequest() {
	p := b.pp
	b.pp = ppPhase{self: p.self, round: p.round, n: p.n}
	b.later(time.Duration(rand.Intn(1500))*time.Millisecond, func() { b.ppChoose(p) })
}

func (b *bot) ppChoose(p ppPhase) {
	if len(p.slots) == 0 {
		b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientPowerPlayChoice", "PowerPlaySlotIndex": -1, "TargetSlotIndex": []int{}})
		return
	}
	use := b.ppUsage()
	sort.SliceStable(p.slots, func(i, j int) bool {
		a, c := p.slots[i], p.slots[j]
		if use[a.typ] != use[c.typ] {
			return use[a.typ] < use[c.typ]
		}
		return prio(a.typ) < prio(c.typ)
	})
	s := p.slots[0]
	targets := append([]int(nil), s.targets...)
	if targetIsChosen(s.target) {
		need := s.count
		if need < 1 {
			need = 1
		}
		if need > len(targets) {
			need = len(targets)
		}
		var others []int
		for _, t := range targets {
			if t != p.self {
				others = append(others, t)
			}
		}
		if len(others) < need { // only self left (single player test)
			others = targets
		}
		rand.Shuffle(len(others), func(i, j int) { others[i], others[j] = others[j], others[i] })
		targets = others[:need]
	}
	if b.ppUsed == nil {
		b.ppUsed = map[int]int{}
	}
	b.ppUsed[s.typ]++
	if b.ppState != "" {
		if f, err := os.OpenFile(b.ppState, os.O_APPEND|os.O_CREATE|os.O_WRONLY, 0o644); err == nil {
			f.WriteString(strconv.Itoa(s.typ) + "\n")
			f.Close()
		}
	}
	b.emit("pp", map[string]any{"slot": s.index, "type": s.typ, "target": s.target, "targets": targets, "round": p.round})
	b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientPowerPlayChoice", "PowerPlaySlotIndex": s.index, "TargetSlotIndex": targets})
}

// effectParts: which obstacles a power play type puts on the victim's phone.
func effectParts(t int) (ice, gloop, bombs, nibblers bool) {
	switch t {
	case ppFreeze:
		ice = true
	case ppBomb:
		bombs = true
	case ppPaint:
		gloop = true
	case ppOverload, ppMask:
		nibblers = true
	case ppGloopFreeze:
		gloop, ice = true, true
	case ppFreezeBomb:
		ice, bombs = true, true
	case ppGloopNibblers:
		gloop, nibblers = true, true
	}
	return
}

// triviaBegin answers a trivia question. Default mode: a random answer after 1.5-4 s. With -powerplays all the
// bot also does what the phone page asks of a player under attack: tap the ice of the chosen answer until it breaks,
// rub its gloop away, and (once) tap a bomb. The stats go out in the ClientTriviaAnswer, as the page does.
func (b *bot) triviaBegin(m map[string]any) {
	as, _ := m["Answers"].([]any)
	type ans struct {
		idx     int
		correct bool
	}
	var list []ans
	for _, x := range as {
		if a, ok := x.(map[string]any); ok {
			d, _ := a["DisplayIndex"].(float64)
			c, _ := a["IsCorrect"].(bool)
			list = append(list, ans{int(d), c})
		}
	}
	sort.Slice(list, func(i, j int) bool { return list[i].idx < list[j].idx })
	pick := -1
	if len(list) > 0 {
		pick = rand.Intn(len(list))
		switch b.answerMode {
		case "correct", "wrong":
			var want []int
			for i, a := range list {
				if a.correct == (b.answerMode == "correct") {
					want = append(want, i)
				}
			}
			if len(want) > 0 {
				pick = want[rand.Intn(len(want))]
			}
		}
	}
	idx := 0
	if pick >= 0 {
		idx = list[pick].idx
	}
	var ice, gloop, bombs, nib bool
	nbomb := 0
	effects, _ := m["PowerPlays"].([]any)
	var types []int
	for _, x := range effects {
		e, _ := x.(map[string]any)
		t, ok := e["PowerType"].(float64)
		if !ok {
			continue
		}
		c, _ := e["Count"].(float64)
		if c < 1 {
			c = 1
		}
		i, g, bo, n := effectParts(int(t))
		ice, gloop, nib = ice || i, gloop || g, nib || n
		if bo {
			bombs = true
			nbomb += int(c) * bombsPerPower
		}
		types = append(types, int(t))
	}
	delay := time.Duration(1500+rand.Intn(2500)) * time.Millisecond
	stats := map[string]any{"NumBombsExploded": 0, "PaintCleared": false, "IceCleared": false, "NumWrongAnswers": 0,
		"TotalPaintLayersPerAnswer": 0, "TotalIceLayersPerAnswer": 0}
	for i := 0; i < 4; i++ {
		stats["PaintLayersClearedAnswer"+strconv.Itoa(i)] = 0
		stats["IceLayersClearedAnswer"+strconv.Itoa(i)] = 0
	}
	if b.ppMode == "all" {
		clearTime := time.Duration(0)
		pos := pick
		if pos < 0 || pos > 3 {
			pos = 0
		}
		if ice {
			stats["TotalIceLayersPerAnswer"] = iceLayers
			stats["IceLayersClearedAnswer"+strconv.Itoa(pos)] = iceLayers
			stats["IceCleared"] = true
			clearTime += iceLayers * 250 * time.Millisecond
		}
		if gloop {
			stats["TotalPaintLayersPerAnswer"] = gloopLayers
			stats["PaintLayersClearedAnswer"+strconv.Itoa(pos)] = gloopLayers
			stats["PaintCleared"] = true
			clearTime += gloopLayers * 400 * time.Millisecond
		}
		if bombs && !b.bombsHit {
			b.bombsHit = true // tap one bomb once, to test the exploded-bomb path
			stats["NumBombsExploded"] = 1
			clearTime += 1300 * time.Millisecond
		}
		delay = 1200*time.Millisecond + clearTime
		if len(types) > 0 {
			b.emit("pp-victim", map[string]any{"types": types, "ice": ice, "gloop": gloop, "bombs": nbomb, "nibbled": nib, "answer": idx})
		}
	}
	stats["TypeString"] = "KnowledgeIsPower.ClientTriviaAnswer"
	stats["ChosenAnswerDisplayIndex"] = idx
	stats["AnswerTime"] = 2.5
	b.later(delay, func() { b.send(stats) })
}
