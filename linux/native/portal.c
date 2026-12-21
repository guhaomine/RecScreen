// XDG ScreenCast grants the app one source and one restricted PipeWire connection.
// Do not connect to the default PipeWire server to look up a user's windows.
#include <gio/gio.h>
#include <gio/gunixfdlist.h>
#include <pipewire/pipewire.h>
#include <spa/param/video/format-utils.h>
#if __has_include(<spa/param/buffers.h>)
#include <spa/param/buffers.h>
#endif
#include <unistd.h>
#include <stdint.h>
#include <string.h>
#include <sys/mman.h>
#include <sys/stat.h>

#define PORTAL "org.freedesktop.portal.Desktop"
#define PATH "/org/freedesktop/portal/desktop"
#define CAST "org.freedesktop.portal.ScreenCast"
#define REQUEST "org.freedesktop.portal.Request"
#define SESSION "org.freedesktop.portal.Session"

static GDBusConnection *bus;
static GMainContext *events;
static char *session;
static guint watch;
static gint ended;
static struct pw_thread_loop *loop;
static struct pw_context *ctx;
static struct pw_core *core;
static struct pw_stream *stream;
static struct spa_hook listener;
static struct spa_video_info_raw format;
static GMutex frame_lock;
static uint8_t *pixels;
static int width, height;
static guint32 source_type;

int portal_is_window(void) { return source_type==2; }

struct request { GVariant *result; int done; };
static void response(GDBusConnection *c, const char *sender, const char *path,
    const char *iface,const char *name,GVariant *params,gpointer user) {
    struct request *r=user;
    guint status;
    g_variant_get(params,"(u@a{sv})",&status,&r->result);
    if (status) g_clear_pointer(&r->result,g_variant_unref);
    r->done=1;
}

static void closed(GDBusConnection *c, const char *sender, const char *path,
    const char *iface,const char *name,GVariant *params,gpointer user) {
    g_atomic_int_set(&ended,1);
}

static gboolean timeout(gpointer data) {
    ((struct request*)data)->done=1;
    return G_SOURCE_REMOVE;
}

static GVariant *ask(const char *method,GVariantBuilder *options) {
    g_autofree char *token=g_strdup_printf("rs%u",g_random_int());
    g_autofree char *sender=g_strdup(g_dbus_connection_get_unique_name(bus)+1);
    g_strdelimit(sender,".",'_');
    g_autofree char *path=g_strdup_printf(PATH "/request/%s/%s",sender,token);
    struct request r={0};
    guint id=g_dbus_connection_signal_subscribe(bus,PORTAL,REQUEST,"Response",path,
        NULL,G_DBUS_SIGNAL_FLAGS_NONE,response,&r,NULL);
    g_variant_builder_add(options,"{sv}","handle_token",g_variant_new_string(token));
    GVariant *args[3]; int n=0;
    if (session) args[n++]=g_variant_new_object_path(session);
    if (!strcmp(method,"Start")) args[n++]=g_variant_new_string("");
    args[n++]=g_variant_builder_end(options);
    g_autoptr(GError) err=NULL;
    g_autoptr(GVariant) reply=g_dbus_connection_call_sync(bus,PORTAL,PATH,CAST,method,
        g_variant_new_tuple(args,n),G_VARIANT_TYPE("(o)"),0,15000,NULL,&err);
    if (reply) {
        GSource *timer=g_timeout_source_new_seconds(180);
        g_source_set_callback(timer,timeout,&r,NULL);
        g_source_attach(timer,events);
        while (!r.done && !g_atomic_int_get(&ended)) g_main_context_iteration(events,TRUE);
        g_source_destroy(timer);
        g_source_unref(timer);
        if (!r.result) g_dbus_connection_call(bus,PORTAL,path,REQUEST,"Close",NULL,NULL,0,1000,NULL,NULL,NULL);
    } else if (err) g_warning("%s: %s",method,err->message);
    g_dbus_connection_signal_unsubscribe(bus,id);
    return r.result;
}

static unsigned caps(const char *name, unsigned fallback) {
    g_autoptr(GVariant) result=g_dbus_connection_call_sync(bus,PORTAL,PATH,
        "org.freedesktop.DBus.Properties","Get",g_variant_new("(ss)",CAST,name),
        G_VARIANT_TYPE("(v)"),0,3000,NULL,NULL);
    if (!result) return fallback;
    g_autoptr(GVariant) value=NULL;
    g_variant_get(result,"(v)",&value);
    return g_variant_get_uint32(value);
}

static int authorize(int cursor,uint32_t *node) {
    GVariantBuilder opts;
    g_variant_builder_init(&opts,G_VARIANT_TYPE_VARDICT);
    g_autofree char *token=g_strdup_printf("session%u",g_random_int());
    g_variant_builder_add(&opts,"{sv}","session_handle_token",g_variant_new_string(token));
    g_autoptr(GVariant) create=ask("CreateSession",&opts);
    if (!create || !g_variant_lookup(create,"session_handle","s",&session)) return -1;
    watch=g_dbus_connection_signal_subscribe(bus,PORTAL,SESSION,"Closed",session,
        NULL,G_DBUS_SIGNAL_FLAGS_NONE,closed,NULL,NULL);
    unsigned sources=caps("AvailableSourceTypes",1)&3;
    unsigned modes=caps("AvailableCursorModes",1);
    g_variant_builder_init(&opts,G_VARIANT_TYPE_VARDICT);
    g_variant_builder_add(&opts,"{sv}","types",g_variant_new_uint32(sources));
    g_variant_builder_add(&opts,"{sv}","multiple",g_variant_new_boolean(FALSE));
    if (cursor && (modes&2)) g_variant_builder_add(&opts,"{sv}","cursor_mode",g_variant_new_uint32(2));
    g_autoptr(GVariant) select=ask("SelectSources",&opts);
    if (!select) return -1;
    g_variant_builder_init(&opts,G_VARIANT_TYPE_VARDICT);
    g_autoptr(GVariant) result=ask("Start",&opts);
    if (!result) return -2;
    g_autoptr(GVariant) streams=g_variant_lookup_value(result,"streams",G_VARIANT_TYPE("a(ua{sv})"));
    if (!streams || !g_variant_n_children(streams)) return -1;
    g_autoptr(GVariant) meta=NULL;
    g_variant_get_child(streams,0,"(u@a{sv})",node,&meta);
    source_type=0;
    g_variant_lookup(meta,"source_type","u",&source_type);
    g_autoptr(GUnixFDList) list=NULL;
    g_autoptr(GVariant) remote=g_dbus_connection_call_with_unix_fd_list_sync(
        bus,PORTAL,PATH,CAST,"OpenPipeWireRemote",g_variant_new("(oa{sv})",session,NULL),
        G_VARIANT_TYPE("(h)"),0,10000,NULL,&list,NULL,NULL);
    if (!remote || !list) return -1;
    gint handle;
    g_variant_get(remote,"(h)",&handle);
    return g_unix_fd_list_get(list,handle,NULL);
}

static void state_changed(void *data, enum pw_stream_state old, enum pw_stream_state state, const char *error) {
    if (error) g_warning("PipeWire: %s", error);
    if (state==PW_STREAM_STATE_ERROR || state==PW_STREAM_STATE_UNCONNECTED)
        g_atomic_int_set(&ended,1);
}

static void param_changed(void *data,uint32_t id,const struct spa_pod *param) {
    if (id!=SPA_PARAM_Format || !param) return;
    if (spa_format_video_raw_parse(param,&format)<0) { g_atomic_int_set(&ended,1); return; }
    uint8_t bytes[512];
    struct spa_pod_builder b=SPA_POD_BUILDER_INIT(bytes,sizeof(bytes));
    const struct spa_pod *buffers=spa_pod_builder_add_object(&b,SPA_TYPE_OBJECT_ParamBuffers,
        SPA_PARAM_Buffers,SPA_PARAM_BUFFERS_dataType,
        SPA_POD_CHOICE_FLAGS_Int((1<<SPA_DATA_MemFd)|(1<<SPA_DATA_MemPtr)));
    pw_stream_update_params(stream,&buffers,1);
}

static void frame_ready(void *data) {
    struct pw_buffer *next,*buf=NULL;
    while ((next=pw_stream_dequeue_buffer(stream))) {
        if (buf) pw_stream_queue_buffer(stream,buf);
        buf=next;
    }
    if (!buf) return;
    int w=format.size.width,h=format.size.height;
    if (!buf->buffer->n_datas) goto done;
    struct spa_data *d=&buf->buffer->datas[0];
    if (!d->chunk || !d->chunk->size) goto done;
    int pitch=d->chunk->stride ? d->chunk->stride : w*4;
    size_t offset=d->chunk->offset;
    if (g_getenv("RECSCREEN_TRACE") && !pixels)
        g_printerr("PipeWire %d x %d, stride %d, type %u, mapped %d, offset %zu, size %u/%u\n",
            w,h,pitch,d->type,d->data!=NULL,offset,d->chunk->size,d->maxsize);
    void *map=MAP_FAILED;
    size_t bytes=(size_t)d->mapoffset+d->maxsize;
    uint8_t *base=d->data;
    if (d->type==SPA_DATA_MemFd) {
        struct stat st;
        if (fstat(d->fd,&st)!=0 || st.st_size<(off_t)bytes) goto done;
        map=mmap(NULL,bytes,PROT_READ,MAP_SHARED,d->fd,0);
        if (map==MAP_FAILED) goto done;
        base=(uint8_t *)map+d->mapoffset;
    }
    if (base && w>0 && h>0 && w<=16384 && h<=16384 &&
        pitch>=w*4 && offset+(size_t)(h-1)*pitch+w*4<=d->maxsize) {
        g_mutex_lock(&frame_lock);
        if (pixels && (width!=w || height!=h)) {
            // A resize invalidates the user's crop. Never silently widen it.
            g_atomic_int_set(&ended,1);
        } else {
            if (!pixels) { width=w; height=h; pixels=g_malloc_n((size_t)w*h,4); }
            for (int y=0;y<h;y++) {
                uint8_t *dst=pixels+y*w*4;
                uint8_t *src=base+offset+(size_t)y*pitch;
                memcpy(dst,src,w*4);
                if (format.format==SPA_VIDEO_FORMAT_RGBx || format.format==SPA_VIDEO_FORMAT_RGBA)
                    for (int x=0;x<w*4;x+=4) { dst[x]=src[x+2]; dst[x+2]=src[x]; }
            }
        }
        g_mutex_unlock(&frame_lock);
    }
    if (map!=MAP_FAILED) munmap(map,bytes);
done:
    pw_stream_queue_buffer(stream,buf);
}

static const struct pw_stream_events callbacks={
    PW_VERSION_STREAM_EVENTS,.state_changed=state_changed,.param_changed=param_changed,.process=frame_ready
};

void portal_close(void) {
    if (loop) pw_thread_loop_stop(loop);
    if (stream) pw_stream_destroy(stream);
    if (core) pw_core_disconnect(core);
    if (ctx) pw_context_destroy(ctx);
    if (loop) pw_thread_loop_destroy(loop);
    loop=NULL; stream=NULL; core=NULL; ctx=NULL;
    if (watch) g_dbus_connection_signal_unsubscribe(bus,watch);
    watch=0;
    if (session) {
        g_dbus_connection_call(bus,PORTAL,session,SESSION,"Close",NULL,NULL,0,2000,NULL,NULL,NULL);
        g_clear_pointer(&session,g_free);
    }
    g_clear_object(&bus);
    g_clear_pointer(&events,g_main_context_unref);
    g_clear_pointer(&pixels,g_free);
    width=height=0;
}

int portal_alive(void) {
    if (!events) return 0;
    while (g_main_context_iteration(events,FALSE)) {}
    return !g_atomic_int_get(&ended);
}

int portal_open(int cursor,int *w,int *h) {
    g_atomic_int_set(&ended,0);
    events=g_main_context_new();
    g_main_context_push_thread_default(events);
    bus=g_bus_get_sync(G_BUS_TYPE_SESSION,NULL,NULL);
    uint32_t node=0;
    int fd=bus ? authorize(cursor,&node) : -1;
    g_main_context_pop_thread_default(events);
    if (fd<0) { portal_close(); return fd; }
    pw_init(NULL,NULL);
    loop=pw_thread_loop_new("RecScreen",NULL);
    if (!loop || !(ctx=pw_context_new(pw_thread_loop_get_loop(loop),NULL,0))) { close(fd); goto fail; }
    core=pw_context_connect_fd(ctx,fd,NULL,0);
    if (!core) goto fail;
    stream=pw_stream_new(core,"RecScreen",pw_properties_new(
        PW_KEY_MEDIA_TYPE,"Video",PW_KEY_MEDIA_CATEGORY,"Capture",PW_KEY_MEDIA_ROLE,"Screen",NULL));
    if (!stream) goto fail;
    pw_stream_add_listener(stream,&listener,&callbacks,NULL);
    uint8_t bytes[1024];
    struct spa_pod_builder b=SPA_POD_BUILDER_INIT(bytes,sizeof(bytes));
    const struct spa_pod *param=spa_pod_builder_add_object(&b,SPA_TYPE_OBJECT_Format,
        SPA_PARAM_EnumFormat,SPA_FORMAT_mediaType,SPA_POD_Id(SPA_MEDIA_TYPE_video),
        SPA_FORMAT_mediaSubtype,SPA_POD_Id(SPA_MEDIA_SUBTYPE_raw),
        SPA_FORMAT_VIDEO_format,SPA_POD_CHOICE_ENUM_Id(5,SPA_VIDEO_FORMAT_BGRx,
            SPA_VIDEO_FORMAT_BGRx,SPA_VIDEO_FORMAT_BGRA,SPA_VIDEO_FORMAT_RGBx,SPA_VIDEO_FORMAT_RGBA));
    if (pw_stream_connect(stream,PW_DIRECTION_INPUT,node,PW_STREAM_FLAG_AUTOCONNECT,
                          &param,1)<0 || pw_thread_loop_start(loop)<0) goto fail;
    for (int i=0;i<600 && portal_alive();i++) {
        g_mutex_lock(&frame_lock);
        *w=width; *h=height;
        g_mutex_unlock(&frame_lock);
        if (*w>0) return 1;
        g_usleep(20000);
    }
fail:
    portal_close();
    return -3;
}

int portal_copy(uint8_t *dst,int stride,int x,int y,int w,int h) {
    g_mutex_lock(&frame_lock);
    int ok=pixels && !g_atomic_int_get(&ended) && x>=0 && y>=0 && w>0 && h>0 &&
        x+w<=width && y+h<=height && stride>=w*4;
    if (ok) for (int i=0;i<h;i++) memcpy(dst+i*stride,pixels+((y+i)*width+x)*4,w*4);
    g_mutex_unlock(&frame_lock);
    return ok;
}
