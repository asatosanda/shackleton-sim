mergeInto(LibraryManager.library, {
  ShackletonDownload: function (name, text) {
    var link = document.createElement('a');
    var url = URL.createObjectURL(new Blob([UTF8ToString(text)], { type: 'text/plain' }));
    link.href = url;
    link.download = UTF8ToString(name);
    link.click();
    setTimeout(function () { URL.revokeObjectURL(url); }, 10000);
  }
});
