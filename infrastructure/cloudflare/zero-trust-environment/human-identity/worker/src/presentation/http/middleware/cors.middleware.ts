import type { NextFunction, Request, Response } from "express";

export function corsMiddleware(
	request: Request,
	response: Response,
	next: NextFunction,
) {
	response.setHeader("Access-Control-Allow-Origin", "*");
	response.setHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
	response.setHeader("Access-Control-Allow-Headers", "Accept, Content-Type");
	response.setHeader("Access-Control-Max-Age", "86400");

	if (request.method === "OPTIONS") {
		response.status(204).end();
		return;
	}

	next();
}
