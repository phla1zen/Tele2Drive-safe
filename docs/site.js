'use strict';
// Set to "owner/repository" for a custom domain.
const configuredRepo = "";
const match = location.hostname.match(/^([a-z0-9-]+)\.github\.io$/i);
const project = location.pathname.split('/').filter(Boolean)[0] || '';
const repo = configuredRepo || (match && /^[\w.-]+$/.test(project) ? match[1]+'/'+project : '');
if (repo) {
  const base = 'https://github.com/' + repo;
  document.querySelectorAll('[data-download]').forEach(a => a.href = base + '/releases/latest');
  document.querySelector('[data-repo]').href = base;
  document.querySelector('[data-security]').href = base+'/blob/main/SECURITY.md';
}
const lang = document.getElementById('lang');
function toggle() {
  const uk = document.documentElement.lang === 'en';
  document.documentElement.lang = uk ? 'uk' : 'en';
  document.querySelectorAll('[data-uk]').forEach(el => {
    el.dataset.en ??= el.textContent;
    el.textContent = uk ? el.dataset.uk : el.dataset.en;
  });
  lang.textContent = uk ? 'English' : 'Українська';
  const shot = document.getElementById('shot');
  shot.src = shot.parentElement.href = uk ? 'images/files-uk.png' : 'images/files.png';
  document.getElementById('guide').href = uk ? 'Guide-UA.txt' : 'Guide-EN.txt';
  if (!repo) document.querySelector('article [data-download]').href = document.getElementById('guide').href;
}
lang.addEventListener('click',toggle);
if (new URLSearchParams(location.search).get('lang') === 'uk') toggle();
