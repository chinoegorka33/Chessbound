"use strict";

const { readFileSync, writeFileSync } = require("node:fs");
const { join } = require("node:path");
const { deflateSync } = require("node:zlib");

const grid = 32;
const art = Buffer.alloc(grid * grid * 4);
const knight = readFileSync(join(__dirname, "../pieces.txt"), "utf8").trim()
  .split(/\r?\n\r?\n/)[1].split(/\r?\n/);
const colors = { "#":"20162a", "o":"f1c98f", "+":"ad6e68", "*":"fff0c5" };

function pixel(x, y, hex) {
  const color = parseInt(hex, 16);
  const at = (y * grid + x) * 4;
  art[at] = color >> 16;
  art[at + 1] = (color >> 8) & 255;
  art[at + 2] = color & 255;
  art[at + 3] = 255;
}

// Stair-step corners and a two-tone frame keep the tile readable at 16 pixels.
for (let y = 1; y <= 30; y++) {
  const start = y === 1 || y === 30 ? 5 : y === 2 || y === 29 ? 3 : y === 3 || y === 28 ? 2 : 1;
  for (let x = start; x < grid - start; x++) {
    const rim = x - start < 2 || grid - start - 1 - x < 2 || y < 3 || y > 28;
    const upper = y < 4 || (x < 4 && y < 23);
    const checker = (Math.floor((x - 3) / 7) + Math.floor((y - 3) / 7)) % 2;
    pixel(x, y, rim ? upper ? "b38a62" : "724b50"
      : y > 24 ? checker ? "364044" : "38304a"
        : checker ? "433750" : "372b46");
  }
}
for (let y = 0; y < knight.length; y++) {
  for (let x = 0; x < knight[y].length; x++) {
    const color = colors[knight[y][x]];
    if (!color) continue;
    for (let dy = 0; dy < 2; dy++)
      for (let dx = 0; dx < 2; dx++) pixel(1 + x * 2 + dx, y * 2 + dy, color);
  }
}

function raster(size) {
  const output = Buffer.alloc(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const source = (Math.floor((y + .5) * grid / size) * grid + Math.floor((x + .5) * grid / size)) * 4;
      art.copy(output, (y * size + x) * 4, source, source + 4);
    }
  }
  return output;
}

function pngChunk(type, data) {
  const bytes = Buffer.concat([Buffer.from(type), data]);
  const result = Buffer.alloc(bytes.length + 8);
  result.writeUInt32BE(data.length);
  bytes.copy(result, 4);
  let crc = 0xffffffff;
  for (const value of bytes) {
    crc ^= value;
    for (let bit = 0; bit < 8; bit++) crc = (crc >>> 1) ^ (crc & 1 ? 0xedb88320 : 0);
  }
  result.writeUInt32BE((crc ^ 0xffffffff) >>> 0, result.length - 4);
  return result;
}

function png(size) {
  const pixels = raster(size), row = size * 4;
  const lines = Buffer.alloc((row + 1) * size);
  const header = Buffer.alloc(13);
  header.writeUInt32BE(size, 0);
  header.writeUInt32BE(size, 4);
  header[8] = 8; header[9] = 6;
  for (let y = 0; y < size; y++) pixels.copy(lines, y * (row + 1) + 1, y * row, (y + 1) * row);
  return Buffer.concat([
    Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]),
    pngChunk("IHDR", header), pngChunk("IDAT", deflateSync(lines)), pngChunk("IEND", Buffer.alloc(0))
  ]);
}

function dib(size) {
  const pixels = raster(size), imageBytes = size * size * 4, maskStride = Math.ceil(size / 32) * 4;
  const bitmap = Buffer.alloc(40 + imageBytes + size * maskStride);
  bitmap.writeUInt32LE(40, 0);
  bitmap.writeInt32LE(size, 4);
  bitmap.writeInt32LE(size * 2, 8);
  bitmap.writeUInt16LE(1, 12);
  bitmap.writeUInt16LE(32, 14);
  bitmap.writeUInt32LE(imageBytes, 20);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const src = ((size - y - 1) * size + x) * 4;
      const dst = 40 + (y * size + x) * 4;
      bitmap[dst] = pixels[src + 2];
      bitmap[dst + 1] = pixels[src + 1];
      bitmap[dst + 2] = pixels[src];
      bitmap[dst + 3] = pixels[src + 3];
      if (!pixels[src + 3]) bitmap[40 + imageBytes + y * maskStride + (x >> 3)] |= 0x80 >> (x % 8);
    }
  }
  return bitmap;
}

function ico() {
  const sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
  const directory = Buffer.alloc(6 + sizes.length * 16);
  directory.writeUInt16LE(1, 2);
  directory.writeUInt16LE(sizes.length, 4);
  let offset = directory.length;
  const images = sizes.map((size, index) => {
    const bitmap = size >= 128 ? png(size) : dib(size);
    const entry = 6 + index * 16;
    directory[entry] = directory[entry + 1] = size % 256;
    directory.writeUInt16LE(1, entry + 4);
    directory.writeUInt16LE(32, entry + 6);
    directory.writeUInt32LE(bitmap.length, entry + 8);
    directory.writeUInt32LE(offset, entry + 12);
    offset += bitmap.length;
    return bitmap;
  });
  return Buffer.concat([directory, ...images]);
}

writeFileSync(join(__dirname, "chess-icon.png"), png(512));
writeFileSync(join(__dirname, "ClassicChess.ico"), ico());
