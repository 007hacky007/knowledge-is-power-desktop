// Selfie flow state machine. States: live -> capturing -> captured -> used;
// retake: captured -> live (or back to nocamera after a placeholder).
// No DOM, imports in Node.

function validShot(r) {
  return !!(r && r.jpeg && r.jpeg.length > 0);
}

// capture() -> Promise<{ jpeg }>; actions = game.actions (profilePhoto)
export function createPhotoFlow({ actions, capture, onError }) {
  const listeners = new Set();
  let destroyed = false;

  const flow = {
    state: 'live',
    still: null,
    placeholder: false,
    on(fn) { listeners.add(fn); return () => listeners.delete(fn); },

    async shutter() {
      if (destroyed || flow.state !== 'live') return false;
      set('capturing');
      let shot;
      try {
        shot = await capture();
      } catch (e) {
        if (destroyed) return false;
        if (onError) onError(e);
        set('live');
        return false;
      }
      if (destroyed) return false;
      if (!validShot(shot)) {
        if (onError) onError(new Error('capture returned no image'));
        set('live');
        return false;
      }
      flow.still = { jpeg: shot.jpeg };
      flow.placeholder = false;
      set('captured');
      return true;
    },

    retake() {
      if (destroyed || flow.state !== 'captured') return false;
      const back = flow.placeholder ? 'nocamera' : 'live';
      flow.still = null;
      flow.placeholder = false;
      set(back);
      return true;
    },

    // the mask was moved, added or taken off
    replaceStill(jpeg) {
      if (destroyed || flow.state !== 'captured' || !jpeg || !jpeg.length) return false;
      flow.still = { jpeg };
      return true;
    },

    use() {
      if (destroyed || flow.state !== 'captured' || !flow.still) return false;
      set('used');
      actions.profilePhoto({ jpeg: flow.still.jpeg });
      return true;
    },

    noCamera() {
      if (destroyed || flow.state === 'used') return;
      flow.still = null;
      flow.placeholder = false;
      set('nocamera');
    },

    usePlaceholder(jpeg) {
      if (destroyed || !jpeg || !jpeg.length) return false;
      if (flow.state !== 'nocamera' && flow.state !== 'live') return false;
      flow.still = { jpeg };
      flow.placeholder = true;
      set('captured');
      return true;
    },

    controls() {
      const s = flow.state;
      return {
        shutter: s === 'live',
        flip: s === 'live',
        retake: s === 'captured',
        use: s === 'captured',
        noCamera: s === 'nocamera',
      };
    },

    destroy() {
      destroyed = true;
      listeners.clear();
    },
  };

  function set(state) {
    flow.state = state;
    for (const fn of [...listeners]) fn(state, flow);
  }

  return flow;
}
