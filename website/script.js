// Everything stays readable without this script: the command can be selected.
const $ = id => document.getElementById(id);

const command = $('command'), copy = $('copy'), message = $('message');
copy.hidden = false;
copy.addEventListener('click', async () => {
  try {
    await navigator.clipboard.writeText(command.textContent);
    message.textContent = copy.dataset.copied;
  } catch {
    getSelection().selectAllChildren(command);
    message.textContent = copy.dataset.selected;
  }
});
