const filmName = '24-the-handoff';
if (new URLSearchParams(location.search).has('render')) {
  document.getElementById('player').hidden = true;
  document.getElementById('stage').hidden = false;
  window.filmReady = import('./film.js').then((mod) => mod.mount());
} else {
  const timing = window.FILM_TIMING;
  const player = document.querySelector('video');
  player.src = filmName + '.mp4';
  const jumps = timing.parts.map((part, i) => {
    const seconds = timing.scenes.find((s) => s.part === i).start;
    const button = document.createElement('button');
    const stamp = document.createElement('span');
    const n = Math.round(seconds);
    stamp.textContent = Math.floor(n / 60) + ':' + String(n % 60).padStart(2, '0');
    button.append(stamp, part);
    button.onclick = () => {
      player.currentTime = seconds;
      player.play();
    };
    document.querySelector('nav').append(button);
    return { button, seconds };
  });
  function update() {
    const current = jumps.findLast((j) => j.seconds <= player.currentTime + 0.001);
    for (const j of jumps) j.button.setAttribute('aria-current', String(j === current));
  }
  player.addEventListener('timeupdate', update);
  update();
}
