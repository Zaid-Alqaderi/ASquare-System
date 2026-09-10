"use client";

import { useEffect, useState } from "react";
import QRCode from "qrcode";

interface QrCodeImageProps {
  value: string;
  alt: string;
}

export function QrCodeImage({ value, alt }: QrCodeImageProps) {
  const [dataUrl, setDataUrl] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;

    QRCode.toDataURL(value, {
      margin: 1,
      width: 192,
      color: {
        dark: "#0f172a",
        light: "#ffffff",
      },
    }).then((url) => {
      if (!cancelled) {
        setDataUrl(url);
      }
    });

    return () => {
      cancelled = true;
    };
  }, [value]);

  if (!dataUrl) {
    return (
      <div
        className="h-48 w-48 rounded-lg border border-asquare-border bg-asquare-soft"
        aria-hidden
      />
    );
  }

  return (
    // QR is a client-generated data URL, not a remote asset.
    // eslint-disable-next-line @next/next/no-img-element
    <img
      src={dataUrl}
      alt={alt}
      className="h-48 w-48 rounded-lg border border-asquare-border bg-white"
    />
  );
}
