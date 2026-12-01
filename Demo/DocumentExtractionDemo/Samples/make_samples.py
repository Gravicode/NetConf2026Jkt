"""Membuat contoh dokumen untuk demo (semua data fiktif).

    pip install reportlab pillow
    python make_samples.py

Hasil: faktur (PDF teks), laporan 2 halaman (PDF teks + tabel), surat hasil scan (PDF tanpa layer teks),
foto struk (JPG), dan screenshot jadwal (PNG).
"""
import io, os, random
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.units import cm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (Paragraph, SimpleDocTemplate, Spacer, Table, TableStyle, ListFlowable, ListItem, PageBreak)
from reportlab.lib.styles import ParagraphStyle

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = 'C:/Windows/Fonts/'
pdfmetrics.registerFont(TTFont('Calibri', FONTS + 'calibri.ttf'))
pdfmetrics.registerFont(TTFont('Calibri-Bold', FONTS + 'calibrib.ttf'))
random.seed(7)

H1 = ParagraphStyle('h1', fontName='Calibri-Bold', fontSize=20, leading=24, spaceAfter=10)
H2 = ParagraphStyle('h2', fontName='Calibri-Bold', fontSize=14, leading=18, spaceBefore=12, spaceAfter=6)
P = ParagraphStyle('p', fontName='Calibri', fontSize=11, leading=15, spaceAfter=6)
SMALL = ParagraphStyle('s', fontName='Calibri', fontSize=9, leading=12, textColor=colors.grey)

GRID = TableStyle([
    ('FONT', (0, 0), (-1, -1), 'Calibri', 10), ('FONT', (0, 0), (-1, 0), 'Calibri-Bold', 10),
    ('BACKGROUND', (0, 0), (-1, 0), colors.HexColor('#E8EEF7')), ('GRID', (0, 0), (-1, -1), 0.5, colors.HexColor('#9AA8B8')),
    ('VALIGN', (0, 0), (-1, -1), 'MIDDLE'), ('TOPPADDING', (0, 0), (-1, -1), 5), ('BOTTOMPADDING', (0, 0), (-1, -1), 5),
])


def footer(c, d):
    c.setFont('Calibri', 9); c.setFillColor(colors.grey)
    c.drawRightString(A4[0] - 2 * cm, 1.2 * cm, f'Halaman {d.page}')


# ---------- 1. Faktur ----------
def faktur():
    doc = SimpleDocTemplate(os.path.join(HERE, 'faktur-kopi-digital.pdf'), pagesize=A4, leftMargin=2 * cm, rightMargin=2 * cm)
    rows = [['No', 'Deskripsi', 'Qty', 'Harga satuan', 'Jumlah'],
            ['1', 'Lisensi aplikasi kasir (tahunan)', '3', 'Rp 2.400.000', 'Rp 7.200.000'],
            ['2', 'Pelatihan staf (sesi 4 jam)', '2', 'Rp 1.500.000', 'Rp 3.000.000'],
            ['3', 'Integrasi QRIS & e-wallet', '1', 'Rp 4.750.000', 'Rp 4.750.000'],
            ['4', 'Dukungan teknis prioritas (bulan)', '12', 'Rp 350.000', 'Rp 4.200.000'],
            ['', '', '', 'Subtotal', 'Rp 19.150.000'], ['', '', '', 'PPN 11%', 'Rp 2.106.500'],
            ['', '', '', 'Total', 'Rp 21.256.500']]
    t = Table(rows, colWidths=[1 * cm, 7.2 * cm, 1.4 * cm, 3.4 * cm, 3.4 * cm])
    t.setStyle(GRID); t.setStyle(TableStyle([('FONT', (3, -1), (-1, -1), 'Calibri-Bold', 10), ('ALIGN', (2, 0), (-1, -1), 'RIGHT')]))
    info = Table([['Kepada', 'Kedai Kopi Senja, Jl. Pajajaran 88, Bogor'], ['Nomor faktur', 'INV/2026/11/0457'],
                  ['Tanggal', '24 November 2026'], ['Jatuh tempo', '8 Desember 2026']], colWidths=[3.5 * cm, 12 * cm])
    info.setStyle(TableStyle([('FONT', (0, 0), (-1, -1), 'Calibri', 10), ('FONT', (0, 0), (0, -1), 'Calibri-Bold', 10)]))
    doc.build([Paragraph('PT Nusantara Kopi Digital', H1), Paragraph('Jl. Sudirman Kav. 21, Jakarta 12920 · NPWP 01.234.567.8-901.000', SMALL),
               Spacer(1, 14), Paragraph('FAKTUR', H2), info, Spacer(1, 14), t, Spacer(1, 16),
               Paragraph('Pembayaran ke rekening BCA 123-456-7890 a.n. PT Nusantara Kopi Digital. '
                         'Mohon cantumkan nomor faktur pada berita transfer.', P)], onFirstPage=footer)


# ---------- 2. Laporan 2 halaman ----------
def laporan():
    doc = SimpleDocTemplate(os.path.join(HERE, 'laporan-komunitas.pdf'), pagesize=A4, leftMargin=2.2 * cm, rightMargin=2.2 * cm)
    sesi = [['Sesi', 'Pembicara', 'Peserta', 'Rating'], ['.NET 11 & Vibe Coding', 'Tim Komunitas', '182', '4,8'],
            ['Agentic Engineering in Practice', 'Tamu industri', '164', '4,7'], ['Blazor & AG-UI', 'Tim Komunitas', '121', '4,6'],
            ['Document AI di .NET', 'Tamu industri', '98', '4,5']]
    t = Table(sesi, colWidths=[6.2 * cm, 4 * cm, 2.4 * cm, 2 * cm]); t.setStyle(GRID)
    bullets = ListFlowable([ListItem(Paragraph(x, P)) for x in [
        'Menambah sesi hands-on dengan durasi minimal 90 menit.',
        'Menyediakan repositori contoh kode sebelum acara dimulai.',
        'Membuka kanal tanya jawab daring selama satu minggu setelah acara.']], bulletType='bullet')
    lorem = ('Komunitas pengembang .NET di Jakarta terus tumbuh sepanjang 2026. Kegiatan bulanan diadakan bergantian '
             'antara meetup tatap muka dan sesi daring, dengan fokus pada kecerdasan buatan, aplikasi web, dan aplikasi lintas platform. ')
    doc.build([
        Paragraph('Laporan Kegiatan Komunitas .NET Jakarta 2026', H1),
        Paragraph('Disusun oleh panitia · November 2026', SMALL), Spacer(1, 8),
        Paragraph('1. Ringkasan', H2), Paragraph(lorem * 2, P),
        Paragraph('Acara puncak tahun ini adalah .NET Conf 2026 Jakarta yang dihadiri lebih dari 200 peserta dari kalangan '
                  'mahasiswa, startup, dan perusahaan.', P),
        Paragraph('2. Statistik sesi', H2), Paragraph('Tabel berikut merangkum jumlah peserta dan rating rata-rata per sesi.', P), t,
        PageBreak(),
        Paragraph('3. Masukan peserta', H2), Paragraph(lorem, P),
        Paragraph('Sebagian besar peserta meminta lebih banyak demo langsung dan contoh kode yang bisa dicoba di rumah.', P),
        Paragraph('4. Rencana 2027', H2), bullets,
        Paragraph('5. Penutup', H2), Paragraph('Terima kasih kepada seluruh relawan, pembicara, dan sponsor yang telah mendukung kegiatan komunitas.', P),
    ], onFirstPage=footer, onLaterPages=footer)


# ---------- helper gambar ----------
def font(name, size): return ImageFont.truetype(FONTS + name, size)


def paper_noise(im, amount=10):
    px = im.load(); w, h = im.size
    for _ in range(w * h // 30):
        x, y = random.randrange(w), random.randrange(h); v = random.randint(-amount, amount)
        r, g, b = px[x, y]; px[x, y] = (max(0, min(255, r + v)), max(0, min(255, g + v)), max(0, min(255, b + v)))
    return im


# ---------- 3. Surat hasil scan (PDF tanpa teks) ----------
def surat_scan():
    W, H = 1240, 1754  # A4 @150 dpi
    im = Image.new('RGB', (W, H), (246, 244, 238)); d = ImageDraw.Draw(im)
    y = 120
    d.text((120, y), 'YAYASAN KOMUNITAS TEKNOLOGI BOGOR', font=font('arialbd.ttf', 34), fill=(30, 30, 30)); y += 50
    d.text((120, y), 'Jl. Raya Pajajaran No. 10, Bogor 16143 · Telp. (0251) 123456', font=font('arial.ttf', 20), fill=(60, 60, 60)); y += 40
    d.line((120, y, W - 120, y), fill=(40, 40, 40), width=3); y += 50
    for label, val in [('Nomor', '045/YKTB/XI/2026'), ('Lampiran', '1 (satu) berkas'), ('Perihal', 'Undangan Narasumber')]:
        d.text((120, y), label, font=font('arial.ttf', 24), fill=(20, 20, 20)); d.text((300, y), ': ' + val, font=font('arial.ttf', 24), fill=(20, 20, 20)); y += 38
    y += 30
    body = ['Kepada Yth.', 'Bapak/Ibu Narasumber', 'di tempat', '',
            'Dengan hormat,', '',
            'Sehubungan dengan kegiatan Workshop "Membangun Agen AI dengan .NET"',
            'yang akan diselenggarakan pada:', '',
            '     Hari / tanggal  : Sabtu, 13 Desember 2026',
            '     Waktu           : 09.00 - 15.00 WIB',
            '     Tempat          : Aula Kampus IPB Baranangsiang, Bogor', '',
            'kami bermaksud mengundang Bapak/Ibu sebagai narasumber untuk sesi',
            '"Agent Harness dan MCP di .NET 11". Konfirmasi kehadiran mohon dikirim',
            'paling lambat 5 Desember 2026.', '',
            'Atas perhatian dan kesediaannya kami ucapkan terima kasih.']
    for line in body:
        d.text((120, y), line, font=font('times.ttf', 27), fill=(25, 25, 25)); y += 40
    y += 40; d.text((W - 480, y), 'Bogor, 20 November 2026', font=font('times.ttf', 27), fill=(25, 25, 25)); y += 40
    d.text((W - 480, y), 'Ketua Panitia,', font=font('times.ttf', 27), fill=(25, 25, 25)); y += 150
    d.text((W - 480, y), 'Rina Kartika', font=font('timesbd.ttf', 27), fill=(25, 25, 25))
    im = paper_noise(im, 14).rotate(-0.8, resample=Image.BICUBIC, fillcolor=(236, 234, 228)).filter(ImageFilter.GaussianBlur(0.6))
    im.save(os.path.join(HERE, 'surat-undangan-scan.pdf'), 'PDF', resolution=150)


# ---------- 4. Foto struk ----------
def struk():
    w, h = 560, 1000
    r = Image.new('RGB', (w, h), (250, 250, 247)); d = ImageDraw.Draw(r); f = font('consola.ttf', 24); fb = font('consolab.ttf', 28)
    y = 40
    def line(t, ff=f, center=False):
        nonlocal y
        x = (w - d.textlength(t, font=ff)) / 2 if center else 30
        d.text((x, y), t, font=ff, fill=(35, 35, 40)); y += 34
    line('TOKO SERBA ADA', fb, True); line('Jl. Merdeka 17 Bogor', center=True); line('NPWP 09.876.543.2-404.000', center=True); line('-' * 38)
    line('24/11/2026 18:42   Kasir: 03'); line('-' * 38)
    for name, qty, price in [('Kopi Bubuk 200g', 1, 32500), ('Gula Pasir 1kg', 2, 17900), ('Susu UHT 1L', 3, 19800),
                             ('Roti Tawar', 1, 16000), ('Telur Ayam 10btr', 1, 28500)]:
        line(name); line(f'  {qty} x {price:,}'.replace(',', '.') + f'{qty * price:>14,}'.replace(',', '.'))
    total = 32500 + 2 * 17900 + 3 * 19800 + 16000 + 28500
    line('-' * 38); line(f'TOTAL{total:>29,}'.replace(',', '.'), fb); line(f'QRIS{total:>30,}'.replace(',', '.')); line('-' * 38)
    line('Terima kasih, selamat belanja!', center=True)
    r = paper_noise(r, 8)
    bg = Image.new('RGB', (900, 1200), (120, 92, 66)); bd = ImageDraw.Draw(bg)
    for i in range(0, 1200, 7): bd.line((0, i, 900, i + random.randint(-3, 3)), fill=(110 + random.randint(0, 20), 84, 60), width=3)
    rr = r.rotate(4, expand=True, resample=Image.BICUBIC, fillcolor=(120, 92, 66))
    bg.paste(rr, (150, 80)); bg = bg.filter(ImageFilter.GaussianBlur(0.7))
    bg.save(os.path.join(HERE, 'foto-struk.jpg'), quality=82)


# ---------- 5. Screenshot jadwal ----------
def jadwal():
    w, h = 1400, 760
    im = Image.new('RGB', (w, h), (255, 255, 255)); d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w, 90), fill=(81, 43, 212)); d.text((40, 24), 'Jadwal .NET Conf 2026 Jakarta', font=font('segoeuib.ttf', 36), fill='white')
    cols = [(40, 'Waktu'), (240, 'Sesi'), (900, 'Pembicara'), (1200, 'Ruang')]
    y = 120
    for x, t in cols: d.text((x, y), t, font=font('segoeuib.ttf', 24), fill=(40, 40, 60))
    y += 46; d.line((30, y, w - 30, y), fill=(200, 200, 215), width=2)
    rows = [('09.00', 'Registrasi & pembukaan', 'MC', 'Hall'), ('10.00', '.NET 11: apa yang baru', 'Tim Komunitas', 'Hall'),
            ('11.00', 'Agent harness dengan 3 library', 'Tim Komunitas', 'Hall'), ('12.00', 'Istirahat & makan siang', '-', 'Lounge'),
            ('13.00', 'Blazor AI components & AG-UI', 'Tamu industri', 'Ruang B'), ('14.00', 'Document extraction di .NET', 'Tamu industri', 'Ruang B'),
            ('15.00', 'Komunitas & project vibe coding', 'Tim Komunitas', 'Hall')]
    for i, row in enumerate(rows):
        y += 14
        if i % 2: d.rectangle((30, y - 8, w - 30, y + 54), fill=(246, 244, 252))
        for (x, _), t in zip(cols, row): d.text((x, y + 6), t, font=font('segoeui.ttf', 24), fill=(30, 30, 40))
        y += 62
    im.save(os.path.join(HERE, 'jadwal-sesi.png'))


if __name__ == '__main__':
    faktur(); laporan(); surat_scan(); struk(); jadwal()
    print('\n'.join(sorted(f for f in os.listdir(HERE) if not f.endswith('.py'))))
