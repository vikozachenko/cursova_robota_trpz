document.addEventListener('click', function (e) {
  var b = e.target.closest('[data-confirm]');
  if (b && !window.confirm(b.getAttribute('data-confirm'))) e.preventDefault();
  var x = e.target.closest('.flash button');
  if (x) x.parentElement.remove();
});
// Запобігання подвійному надсиланню форм
document.addEventListener('submit', function (e) {
  var f = e.target;
  if (f.dataset.busy === '1') { e.preventDefault(); return; }
  f.dataset.busy = '1';
  setTimeout(function () { f.dataset.busy = '0'; }, 4000);
});
