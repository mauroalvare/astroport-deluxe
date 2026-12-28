{
  // The film starts when the page is ready, and never for someone who asked for less motion or less data.
  const film = document.getElementById('film'), pause = document.getElementById('pause');
  const calm = matchMedia('(prefers-reduced-motion: reduce)').matches || navigator.connection?.saveData;
  const show = () => {
    pause.classList.toggle('off', film.paused);
    pause.firstElementChild.textContent = film.paused ? pause.dataset.play : pause.dataset.pause;
  };
  const start = () => { if (!film.src) film.src = film.dataset.src; film.play().catch(() => {}); };
  for (const what of ['play', 'pause']) film.addEventListener(what, show);
  let asked = false;
  pause.addEventListener('click', () => { asked = !film.paused; if (film.paused) start(); else film.pause(); });
  pause.hidden = false; show();
  if (!calm) addEventListener('load', () => {
    new IntersectionObserver(([e]) => { if (e.isIntersecting) { if (!asked) start(); } else film.pause(); }).observe(film);
  });

  // Once the page moves, what passes under the bar must not show through its words.
  const bar = document.querySelector('.top'), moved = () => bar.classList.toggle('down', scrollY > 24);
  addEventListener('scroll', moved, { passive: true }); moved();

  // The language chosen by hand is remembered.
  for (const a of document.querySelectorAll('.tongues a')) a.addEventListener('click', () => { try { localStorage.setItem('language', a.lang); } catch {} });
  const tongues = document.querySelector('.tongues');
  addEventListener('click', e => { if (!tongues.contains(e.target)) tongues.open = false; });
  addEventListener('keydown', e => { if (e.key === 'Escape' && tongues.open) { tongues.open = false; tongues.firstElementChild.focus(); } });

  // On Linux its download goes first.
  const linux = document.getElementById('linux'), get = document.getElementById('get');
  if (linux && /Linux/.test(navigator.platform) && !/Android/.test(navigator.userAgent)) {
    for (const what of ['href', 'textContent']) [get[what], linux[what]] = [linux[what], get[what]];
    get.textContent = linux.dataset.long; linux.textContent = 'Windows';
  }
}
