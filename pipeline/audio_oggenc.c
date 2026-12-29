/* oggenc-lite: 16-bit PCM WAV -> Ogg Vorbis (libvorbis VBR). Usage: kip-oggenc <quality 0..1> <serial> in.wav out.ogg
   Built by pipeline/audio_tools.py from the pinned libogg and libvorbis sources. */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
#include <vorbis/vorbisenc.h>

static uint32_t u32(const unsigned char *p) { return p[0] | p[1] << 8 | p[2] << 16 | (uint32_t)p[3] << 24; }
static uint16_t u16(const unsigned char *p) { return p[0] | p[1] << 8; }

int main(int argc, char **argv)
{
    if (argc != 5) return 2;
    float q = (float)atof(argv[1]);
    int serial = atoi(argv[2]);
    FILE *f = fopen(argv[3], "rb");
    if (!f) return 3;
    fseek(f, 0, SEEK_END); long n = ftell(f); fseek(f, 0, SEEK_SET);
    unsigned char *d = malloc(n);
    if (fread(d, 1, n, f) != (size_t)n) return 3;
    fclose(f);
    if (n < 12 || memcmp(d, "RIFF", 4) || memcmp(d + 8, "WAVE", 4)) return 4;
    int ch = 0, rate = 0, bits = 0; const unsigned char *pcm = NULL; long pcmlen = 0;
    for (long p = 12; p + 8 <= n;) {
        uint32_t sz = u32(d + p + 4);
        if (!memcmp(d + p, "fmt ", 4)) { ch = u16(d + p + 10); rate = u32(d + p + 12); bits = u16(d + p + 22); }
        else if (!memcmp(d + p, "data", 4)) { pcm = d + p + 8; pcmlen = (long)sz; if (p + 8 + pcmlen > n) pcmlen = n - p - 8; break; }
        p += 8 + sz + (sz & 1);
    }
    if (!pcm || bits != 16 || ch < 1 || ch > 2) return 5;
    long frames = pcmlen / (2 * ch);
    vorbis_info vi; vorbis_comment vc; vorbis_dsp_state vd; vorbis_block vb; ogg_stream_state os; ogg_page og; ogg_packet op;
    vorbis_info_init(&vi);
    if (vorbis_encode_init_vbr(&vi, ch, rate, q)) return 6;
    vorbis_comment_init(&vc);
    vorbis_analysis_init(&vd, &vi); vorbis_block_init(&vd, &vb); ogg_stream_init(&os, serial);
    FILE *o = fopen(argv[4], "wb");
    if (!o) return 7;
    ogg_packet h1, h2, h3;
    vorbis_analysis_headerout(&vd, &vc, &h1, &h2, &h3);
    ogg_stream_packetin(&os, &h1); ogg_stream_packetin(&os, &h2); ogg_stream_packetin(&os, &h3);
    while (ogg_stream_flush(&os, &og)) { fwrite(og.header, 1, og.header_len, o); fwrite(og.body, 1, og.body_len, o); }
    long pos = 0;
    for (;;) {
        long chunk = frames - pos > 4096 ? 4096 : frames - pos;
        if (chunk <= 0) vorbis_analysis_wrote(&vd, 0);
        else {
            float **buf = vorbis_analysis_buffer(&vd, (int)chunk);
            for (long i = 0; i < chunk; i++)
                for (int c = 0; c < ch; c++)
                    buf[c][i] = (int16_t)u16(pcm + 2 * ((pos + i) * ch + c)) / 32768.f;
            vorbis_analysis_wrote(&vd, (int)chunk); pos += chunk;
        }
        while (vorbis_analysis_blockout(&vd, &vb) == 1) {
            vorbis_analysis(&vb, NULL); vorbis_bitrate_addblock(&vb);
            while (vorbis_bitrate_flushpacket(&vd, &op)) {
                ogg_stream_packetin(&os, &op);
                while (ogg_stream_pageout(&os, &og)) { fwrite(og.header, 1, og.header_len, o); fwrite(og.body, 1, og.body_len, o); }
            }
        }
        if (chunk <= 0) break;
    }
    while (ogg_stream_flush(&os, &og)) { fwrite(og.header, 1, og.header_len, o); fwrite(og.body, 1, og.body_len, o); }
    fclose(o);
    return 0;
}
