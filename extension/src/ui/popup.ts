document.getElementById('openSidePanel')?.addEventListener('click', async () => {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  if (tab?.windowId && (chrome as any).sidePanel?.open) {
    await (chrome as any).sidePanel.open({ windowId: tab.windowId });
  }
  window.close();
});
