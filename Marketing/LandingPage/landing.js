(() => {
  const selector = document.querySelector('#language-switch');
  const preferenceKey = 'jrc-landing-language';
  const targets = [
    ['data-copy', 'textContent'],
    ['data-copy-alt', 'alt'],
    ['data-copy-label', 'aria-label'],
    ['data-copy-content', 'content'],
  ].flatMap(([marker, attribute]) =>
    Array.from(document.querySelectorAll(`[${marker}]`), (element) => ({
      element,
      key: element.getAttribute(marker),
      attribute,
      fallback: attribute === 'textContent' ? element.textContent : element.getAttribute(attribute),
    }))
  );
  let locale = 'zh-Hans';

  const copy = (key) => landingLocales[locale][key];
  const refreshDemo = mountRocketDemo(copy);

  function setLocale(requested) {
    const code = requested === 'zh-CN' ? 'zh-Hans' : requested;
    locale = Object.hasOwn(landingLocales, code) ? code : 'zh-Hans';
    document.documentElement.lang = locale;
    selector.value = locale;

    for (const { element, key, attribute, fallback } of targets) {
      const value = copy(key) ?? fallback;
      if (attribute === 'textContent') element.textContent = value;
      else element.setAttribute(attribute, value);
    }

    refreshDemo();
  }

  const list = document.querySelector('#native-languages');
  for (const option of selector.options) {
    const item = document.createElement('li');
    item.lang = option.lang;
    item.textContent = option.textContent;
    list.append(item);
  }

  try {
    setLocale(localStorage.getItem(preferenceKey));
  } catch {
    setLocale('zh-Hans');
  }
  document.querySelector('#language-control').hidden = false;
  selector.addEventListener('change', () => {
    setLocale(selector.value);
    try {
      localStorage.setItem(preferenceKey, locale);
    } catch {
      // Language switching still works when storage is unavailable on a local file.
    }
  });

  const film = document.querySelector('#hero-film');
  const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
  if (!reducedMotion.matches && !navigator.connection?.saveData) {
    const autoplayOnce = new IntersectionObserver(([entry]) => {
      if (!entry.isIntersecting) return;
      autoplayOnce.disconnect();
      if (!reducedMotion.matches && film.currentTime === 0) film.play().catch(() => {});
    }, { threshold: 0.4 });
    autoplayOnce.observe(film);
  }
})();
