import { HttpException, HttpStatus } from '@nestjs/common';

// Error API bentuknya { code, message }, code sama dengan Error v1
// (.NET): not_found, validation, conflict.
export function notFoundError(message: string): HttpException {
  return new HttpException(
    { code: 'not_found', message },
    HttpStatus.NOT_FOUND,
  );
}

export function validationError(message: string): HttpException {
  return new HttpException(
    { code: 'validation', message },
    HttpStatus.BAD_REQUEST,
  );
}

export function conflictError(message: string): HttpException {
  return new HttpException(
    { code: 'conflict', message },
    HttpStatus.CONFLICT,
  );
}

export function isUniqueViolation(error: unknown): boolean {
  return (
    typeof error === 'object' &&
    error !== null &&
    'code' in error &&
    (error as { code?: unknown }).code === 'P2002'
  );
}

// Paginasi meniru PaginationParams v1: page minimal 1, pageSize
// bawaan 10 dan maksimal 100.
export function normalizePaging(page?: number, pageSize?: number) {
  return {
    page: !page || page < 1 ? 1 : Math.floor(page),
    pageSize:
      !pageSize || pageSize < 1 ? 10 : Math.min(Math.floor(pageSize), 100),
  };
}
