import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Output standalone supaya image Docker tetap kecil.
  output: "standalone",
};

export default nextConfig;
