"""GTK test process. Run only on an isolated test display."""
import gi
gi.require_version("Gtk", "3.0")
from gi.repository import Gtk
import sys

window = Gtk.Window(title="KeyFlip fixture")
window.set_default_size(700, 500)
view = Gtk.TextView()
view.get_buffer().set_text("اول\nsghl o,f isjd\nlast\nاثممخ")
view.get_buffer().place_cursor(view.get_buffer().get_iter_at_offset(17))
if sys.argv[1:] == ["draft"]:
    view.get_buffer().set_text(sys.stdin.read())
elif len(sys.argv) > 1:
    view = Gtk.Entry()
    if sys.argv[1] == "password":
        view.set_visibility(False)
    view.set_text("hi sghl and more")
    if sys.argv[1] == "writing":
        view.set_text("hi teh and more")
    if sys.argv[1] == "limited":
        view.set_max_length(len(view.get_text()) + 2)
window.add(view)
window.show_all()
view.grab_focus()
if isinstance(view, Gtk.Entry):
    view.select_region(3, 6 if sys.argv[1] == "writing" else 7)
window.connect("destroy", Gtk.main_quit)
Gtk.main()
