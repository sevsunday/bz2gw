import { NextResponse } from 'next/server';
import { cache } from '@/lib/cache';

const startTime = Date.now();

export async function GET() {
  return NextResponse.json({
    status: 'ok',
    uptime: Math.floor((Date.now() - startTime) / 1000),
    timestamp: new Date().toISOString(),
    cacheSize: cache.size(),
  });
}
