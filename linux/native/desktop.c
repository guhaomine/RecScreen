// X11 helpers. Only the UI thread owns this display connection.
#include <X11/Xlib.h>
#include <X11/Xutil.h>
#include <X11/Xatom.h>
#include <X11/keysym.h>
#include <X11/extensions/shape.h>
#include <stdint.h>
#include <string.h>
#include <stdlib.h>

typedef struct { int x, y, w, h; Window id; } rect;
static Display *display;
static Window root, sides[4];
static int failed;
static int ignore(Display *d, XErrorEvent *e) {
    if (d == display) failed = 1;
    return 0;
}

static int grab(KeySym sym) {
    unsigned masks[] = {0, LockMask, Mod2Mask, LockMask | Mod2Mask};
    XSync(display, False);
    failed = 0;
    for (int i=0;i<4;i++)
        XGrabKey(display, XKeysymToKeycode(display,sym), masks[i], root,
                 False, GrabModeAsync, GrabModeAsync);
    XSync(display, False);
    if (failed) XUngrabKey(display, XKeysymToKeycode(display,sym), AnyModifier, root);
    return !failed;
}

int desktop_open(void) {
    if (!(display = XOpenDisplay(NULL))) return -1;
    root = DefaultRootWindow(display);
    XSetErrorHandler(ignore);
    int ready = grab(XK_F9);
    return ready | (grab(XK_F10) << 1);
}

int desktop_keys(void) {
    XEvent ev;
    while (display && XPending(display)) {
        XNextEvent(display, &ev);
        if (ev.type == KeyRelease) {
            KeySym sym = XLookupKeysym(&ev.xkey,0);
            if (sym == XK_F9) return 9;
            if (sym == XK_F10) return 10;
        }
    }
    return 0;
}

static unsigned long *props(Window win, const char *name, Atom type, unsigned long *count) {
    Atom actual; int bits; unsigned long more;
    unsigned char *data = NULL;
    XGetWindowProperty(display,win,XInternAtom(display,name,False),0,4096,False,
                       type,&actual,&bits,count,&more,&data);
    if (actual == type && bits == 32 && *count) return (unsigned long *)data;
    if (data) XFree(data);
    return NULL;
}

// Return -1 for a closed window and 0 when it is temporarily unmapped.
int desktop_window(Window win, rect *box) {
    XWindowAttributes attr; Window child;
    if (!XGetWindowAttributes(display,win,&attr)) return -1;
    if (attr.map_state != IsViewable) return 0;
    if (!XTranslateCoordinates(display,win,root,0,0,&box->x,&box->y,&child)) return -1;
    box->w = attr.width; box->h = attr.height; box->id = win;
    return 1;
}

int desktop_list(rect *out, int capacity) {
    unsigned long n = 0;
    Window *wins = props(root,"_NET_CLIENT_LIST_STACKING",XA_WINDOW,&n);
    if (!wins) {
        Window parent, top; unsigned int count;
        if (!XQueryTree(display,root,&top,&parent,&wins,&count)) return 0;
        n = count;
    }
    int used = 0;
    Atom desktop = XInternAtom(display,"_NET_WM_WINDOW_TYPE_DESKTOP",False);
    Atom dock = XInternAtom(display,"_NET_WM_WINDOW_TYPE_DOCK",False);
    while (n && used < capacity) {
        Window id = wins[--n];
        rect b;
        if (desktop_window(id,&b)!=1 || b.w<64 || b.h<64) continue;
        unsigned long len;
        Atom *kind = props(id,"_NET_WM_WINDOW_TYPE",XA_ATOM,&len);
        int skip = kind && (*kind == desktop || *kind == dock);
        if (kind) XFree(kind);
        if (!skip) out[used++] = b;
    }
    if (wins) XFree(wins);
    return used;
}

int desktop_image(int x, int y, int w, int h, unsigned char *dst, int stride) {
    XImage *im = XGetImage(display,root,x,y,w,h,AllPlanes,ZPixmap);
    if (!im) return 0;
    if (im->bits_per_pixel == 32 && im->red_mask == 0xff0000) {
        for (int i=0;i<h;i++) memcpy(dst+i*stride,im->data+i*im->bytes_per_line,w*4);
    } else {
        for (int i=0;i<h;i++) for (int j=0;j<w;j++) {
            unsigned long p = XGetPixel(im,j,i);
            unsigned char *d = dst+i*stride+j*4;
            unsigned long masks[3] = {im->blue_mask, im->green_mask, im->red_mask};
            for (int c=0;c<3;c++) d[c] = masks[c] ? 255UL*(p&masks[c])/masks[c] : 0;
        }
    }
    XDestroyImage(im);
    return 1;
}

// Place each input-transparent edge outside the captured pixels.
void desktop_border(int x, int y, int w, int h, unsigned int rgb) {
    if (!display) return;
    int edges[4][4] = {{x-3,y-3,w+6,3},{x-3,y+h,w+6,3},{x-3,y,3,h},{x+w,y,3,h}};
    for (int i=0;i<4;i++) {
        if (!rgb) {
            if (sides[i]) XUnmapWindow(display,sides[i]);
            continue;
        }
        if (!sides[i]) {
            XSetWindowAttributes attr = {.override_redirect=True};
            sides[i]=XCreateWindow(display,root,0,0,1,1,0,CopyFromParent,InputOutput,
                                  CopyFromParent,CWOverrideRedirect,&attr);
            XShapeCombineRectangles(display,sides[i],ShapeInput,0,0,NULL,0,ShapeSet,Unsorted);
        }
        int *b = edges[i];
        XMoveResizeWindow(display,sides[i],b[0],b[1],b[2],b[3]);
        XSetWindowBackground(display,sides[i],rgb);
        XClearWindow(display,sides[i]);
        XMapRaised(display,sides[i]);
    }
    XFlush(display);
}
